using System;
using System.Collections.Generic;
using LGameFramework.Core;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;
using UObject = UnityEngine.Object;

namespace AddressableResources
{
    /// <summary>实现资源服务的请求、实例操作和缓存释放流程。</summary>
    public sealed partial class ResourceManager
    {
        private readonly ResourceRuntime runtime = new ResourceRuntime();
        private readonly RecycleFactory recycleFactory = RecycleFactory.Shared;
        private readonly Dictionary<(string Address, Type AssetType), AssetEntry> assetEntries =
            new Dictionary<(string Address, Type AssetType), AssetEntry>();
        private readonly LinkedList<IResourceReference> entries = new LinkedList<IResourceReference>();
        private readonly Dictionary<IResourceReference, int> pendingRequests = new Dictionary<IResourceReference, int>();
        private readonly Queue<PrewarmRequest> prewarmRequests = new Queue<PrewarmRequest>();
        private readonly Dictionary<UObject, List<AssetEntry>> assetDeliveries = new Dictionary<UObject, List<AssetEntry>>(ObjectReferenceComparer.Instance);

        private readonly ObjectPoolManager poolManager;
        private ResourceConfiguration.Pool[] startupPrewarms;
        private Transform poolRoot;
        private Transform staging;
        private LinkedListNode<IResourceReference> entryCursor;
        private bool isStopping;

        private double CurrentTime => Time.realtimeSinceStartupAsDouble;

        private void InitializeRoots(Transform root)
        {
            poolRoot = new GameObject("Idle instances").transform;
            poolRoot.SetParent(root, false);
            staging = new GameObject("Inactive staging").transform;
            staging.SetParent(root, false);
            staging.gameObject.SetActive(false);
        }

        private void ReportException(Exception exception)
        {
            Debug.LogException(exception);
        }

        private void EnsureRunning()
        {
            if (isStopping)
            {
                throw new InvalidOperationException("ResourceManager is shutting down");
            }
        }

        private static void ValidateAddress(string address)
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                throw new ArgumentException("Address is required", nameof(address));
            }
        }

        private void ScheduleStartupPrewarm(string address, int configuredCount)
        {
            if (isStopping)
            {
                return;
            }

            int count = Math.Min(configuredCount, poolManager.GetCapacity(address));
            if (count > 0)
            {
                Prewarm(address, count, ReportStartupPrewarmResult);
            }
        }

        private void ReportStartupPrewarmResult(Result<int> result)
        {
            if (!result.Success)
            {
                ReportException(result.Error);
            }
        }

        private static AsyncOperationHandle StartLoad<TAsset>(string address) where TAsset : UObject
        {
            try
            {
                return Addressables.LoadAssetAsync<TAsset>(address);
            }
            catch (Exception exception)
            {
                return Addressables.ResourceManager.CreateCompletedOperationWithException<TAsset>(null, exception);
            }
        }

        private PrefabEntry GetOrCreatePrefabEntry(string address)
        {
            if (runtime.TryGetPrefabEntry(address, out PrefabEntry entry))
            {
                return entry;
            }

            AsyncOperationHandle handle = StartLoad<GameObject>(address);
            entry = recycleFactory.Create<PrefabEntry>();
            entry.Initialize(address, handle, CurrentTime);
            runtime.RegisterPrefabEntry(entry);
            entries.AddLast(entry);
            return entry;
        }

        private AssetEntry GetOrCreateAssetEntry<TAsset>(string address) where TAsset : UObject
        {
            var key = (address, typeof(TAsset));
            if (assetEntries.TryGetValue(key, out AssetEntry entry))
            {
                return entry;
            }

            entry = new AssetEntry(key, StartLoad<TAsset>(address), CurrentTime);
            assetEntries.Add(key, entry);
            entries.AddLast(entry);
            return entry;
        }

        /// <summary>通过 Addressables 的完成回调继续请求，并保护共享句柄直到交付或取消处理结束。</summary>
        private RequestHandle OnLoadCompleted(
            IResourceReference entry, AsyncOperationHandle handle, UObject owner, Action<Request> onLoaded)
        {
            var request = new Request { Owner = owner };
            pendingRequests.TryGetValue(entry, out int count);
            pendingRequests[entry] = count + 1;
            try
            {
                handle.Completed += _ =>
                {
                    try
                    {
                        if (isStopping || !request.IsValid)
                        {
                            request.Finish();
                        }
                        else
                        {
                            onLoaded(request);
                        }
                    }
                    catch (Exception exception)
                    {
                        request.Finish();
                        ReportException(exception);
                    }
                    finally
                    {
                        // 正在预热的请求保留保护，由预热结束时归还。
                        if (request.IsDone)
                        {
                            ReleaseRequestProtection(entry);
                        }
                    }
                };
            }
            catch
            {
                ReleaseRequestProtection(entry);
                throw;
            }

            return new RequestHandle(request);
        }

        private void ReleaseRequestProtection(IResourceReference entry)
        {
            int count = pendingRequests[entry] - 1;
            if (count == 0)
            {
                pendingRequests.Remove(entry);
            }
            else
            {
                pendingRequests[entry] = count;
            }
        }

        private static Exception GetLoadError<TAsset>(AsyncOperationHandle handle, string address, out TAsset asset)
            where TAsset : UObject
        {
            asset = handle.Status == AsyncOperationStatus.Succeeded ? handle.Result as TAsset : null;
            if (asset != null)
            {
                return null;
            }

            return handle.OperationException ?? new InvalidOperationException("Wrong or null asset at " + address);
        }

        private void CompleteSpawn(Request pendingRequest, PrefabEntry entry, Action<Result<SpawnedInstance>> callback)
        {
            Exception error = GetLoadError(entry.Handle, entry.Key, out GameObject prefab);
            if (error != null)
            {
                DeliverResult(pendingRequest, callback, new Result<SpawnedInstance>(default, error));
                return;
            }

            InstanceRecord record = null;
            try
            {
                record = TakeInstanceRecord(entry.Key);
                if (record == null)
                {
                    CreateInstance(entry, prefab);
                    record = TakeInstanceRecord(entry.Key);
                    if (record == null)
                    {
                        throw new InvalidOperationException("The new pooled instance is unavailable.");
                    }
                }

                SpawnedInstance value = ActivateBorrowedInstance(record);
                // 激活时的业务回调可能取消请求或关闭服务，交付前必须再次确认。
                if (!pendingRequest.IsValid || isStopping || record.Instance == null || record.State != InstanceState.Borrowed)
                {
                    BeginDestroy(record);
                    pendingRequest.Finish();
                    return;
                }

                DeliverResult(pendingRequest, callback, new Result<SpawnedInstance>(value));
            }
            catch (Exception exception)
            {
                if (record != null)
                {
                    BeginDestroy(record);
                }

                DeliverResult(pendingRequest, callback, new Result<SpawnedInstance>(default, exception));
            }
        }

        private void CompleteAssetLoad<TAsset>(Request pendingRequest, AssetEntry entry, Action<Result<TAsset>> callback)
            where TAsset : UObject
        {
            Exception error = GetLoadError(entry.Handle, entry.Key.Address, out TAsset value);
            if (error != null)
            {
                DeliverResult(pendingRequest, callback, new Result<TAsset>(null, error));
                return;
            }

            entry.RefCount++;
            entry.IdleSince = -1;
            if (!assetDeliveries.TryGetValue(value, out List<AssetEntry> ledger))
            {
                ledger = new List<AssetEntry>();
                assetDeliveries.Add(value, ledger);
            }

            ledger.Add(entry);
            DeliverResult(pendingRequest, callback, new Result<TAsset>(value));
        }

        private void BeginPrewarm(Request request, PrefabEntry entry, int count, Action<Result<int>> callback)
        {
            Exception error = GetLoadError(entry.Handle, entry.Key, out GameObject prefab);
            if (error != null || count == 0)
            {
                DeliverResult(request, callback, new Result<int>(0, error));
                return;
            }

            prewarmRequests.Enqueue(new PrewarmRequest(request, entry, prefab, count, callback));
        }

        private void AdvancePrewarms()
        {
            // 每个已就绪的预热请求每帧最多创建一个实例。
            int count = prewarmRequests.Count;
            for (int index = 0; index < count && prewarmRequests.Count != 0; index++)
            {
                PrewarmRequest prewarm = prewarmRequests.Dequeue();
                Request request = prewarm.Request;
                try
                {
                    if (isStopping || !request.IsValid)
                    {
                        request.Finish();
                        continue;
                    }

                    CreateInstance(prewarm.Entry, prewarm.Prefab);
                    prewarm.CompletedCount++;
                    if (isStopping || !request.IsValid)
                    {
                        request.Finish();
                    }
                    else if (prewarm.CompletedCount == prewarm.Count)
                    {
                        DeliverResult(request, prewarm.Callback, new Result<int>(prewarm.CompletedCount));
                    }
                }
                catch (Exception exception)
                {
                    if (isStopping || !request.IsValid)
                    {
                        request.Finish();
                    }
                    else
                    {
                        DeliverResult(request, prewarm.Callback, new Result<int>(prewarm.CompletedCount, exception));
                    }
                }
                finally
                {
                    if (request.IsDone)
                    {
                        ReleaseRequestProtection(prewarm.Entry);
                    }
                    else
                    {
                        prewarmRequests.Enqueue(prewarm);
                    }
                }
            }
        }

        /// <summary>记录已加载的 Prefab 预热进度和最终交付所需的状态。</summary>
        private sealed class PrewarmRequest
        {
            internal Request Request { get; }
            internal PrefabEntry Entry { get; }
            internal GameObject Prefab { get; }
            internal int Count { get; }
            internal Action<Result<int>> Callback { get; }
            internal int CompletedCount { get; set; }

            internal PrewarmRequest(Request request, PrefabEntry entry, GameObject prefab, int count, Action<Result<int>> callback)
            {
                Request = request;
                Entry = entry;
                Prefab = prefab;
                Count = count;
                Callback = callback;
            }
        }

        private void DeliverResult<TAsset>(Request request, Action<Result<TAsset>> callback, Result<TAsset> result)
        {
            request.Finish();
            // 回调返回后才撤销请求保护，防止业务重入时提前释放句柄。
            try
            {
                callback?.Invoke(result);
            }
            catch (Exception exception)
            {
                ReportException(exception);
            }
        }

        private void CreateInstance(PrefabEntry entry, GameObject prefab)
        {
            GameObjectPool pool = poolManager.GetOrCreateGameObjectPool(entry.Key);
            GameObject instanceObject = UObject.Instantiate(prefab, staging, false);
            InstanceRecord record = recycleFactory.Create<InstanceRecord>();
            runtime.RegisterInstance(record, entry, instanceObject);
            try
            {
                // 在暂存根下先关闭实例，首次预热不会触发业务激活回调。
                instanceObject.SetActive(false);
                instanceObject.transform.SetParent(poolRoot, false);
                if (isStopping || instanceObject == null)
                {
                    throw new InvalidOperationException("The instance could not finish initialization.");
                }

                PutIdleInstance(pool, record);
            }
            catch
            {
                BeginDestroy(record);
                throw;
            }
        }

        private SpawnedInstance ActivateBorrowedInstance(InstanceRecord record)
        {
            record.Instance.transform.SetParent(null, false);
            // 仅解除父子关系仍可能留在持久化场景，借出时需要明确移入业务场景。
            SceneManager.MoveGameObjectToScene(record.Instance, SceneManager.GetActiveScene());
            record.Instance.SetActive(true);
            return new SpawnedInstance(runtime, record);
        }

        private void PutIdleInstance(GameObjectPool pool, InstanceRecord record)
        {
            pool.Put(record.Instance);
            record.IdleSince = CurrentTime;
            record.State = InstanceState.Pooled;
        }

        private void BeginDestroy(InstanceRecord record)
        {
            if (record.State == InstanceState.Dead || record.State == InstanceState.Destroying)
            {
                return;
            }

            poolManager.RemoveFromPool(record);
            record.State = InstanceState.Destroying;
            SubmitDestroy(record.Instance);
        }

        private static void SubmitDestroy(GameObject instance)
        {
            if (instance != null)
            {
                UObject.Destroy(instance);
            }
        }

        /// <summary>由应用在 Unity 主线程每帧调用，推进预热、销毁确认和资源回收。</summary>
        public void Tick()
        {
            if (IsShutdownComplete)
            {
                return;
            }

            if (startupPrewarms != null)
            {
                ResourceConfiguration.Pool[] pending = startupPrewarms;
                startupPrewarms = null;
                foreach (ResourceConfiguration.Pool pool in pending)
                {
                    ScheduleStartupPrewarm(pool.Address, pool.PrewarmCount);
                }
            }

            AdvancePrewarms();
            poolManager.ProcessCleanup(DestroyBudget);
            ScanInstances(ScanBudget);
            EvictIdleEntries(EntryBudget);
            CompleteShutdownIfDrained();
        }

        /// <summary>宿主已失去帧驱动时提交剩余销毁，仅释放已确认安全的资源引用。</summary>
        public void FinishWithoutFrameDriver()
        {
            Shutdown();
            if (IsShutdownComplete)
            {
                return;
            }

            AdvancePrewarms();
            poolManager.ProcessCleanup(int.MaxValue);
            ScanInstances(int.MaxValue);
            EvictIdleEntries(int.MaxValue);
            CompleteShutdownIfDrained();
            if (!IsShutdownComplete)
            {
                // 宿主可能仍存活，但已没有入口继续驱动。释放节点不代表子实例已确认销毁。
                DestroyOwnedRoots();
                Debug.LogError("ResourceManager shutdown interrupted: instances or loads remain pending. Pending handles were retained for safety.");
            }
        }

        private void CompleteShutdownIfDrained()
        {
            if (isStopping && !IsShutdownComplete && runtime.LiveInstanceCount == 0 && entries.Count == 0)
            {
                DestroyOwnedRoots();
                IsShutdownComplete = true;
            }
        }

        private void DestroyOwnedRoots()
        {
            if (poolRoot != null)
            {
                SubmitDestroy(poolRoot.gameObject);
                poolRoot = null;
            }

            if (staging != null)
            {
                SubmitDestroy(staging.gameObject);
                staging = null;
            }
        }

        private InstanceRecord TakeInstanceRecord(string address)
        {
            if (!(poolManager.Find<GameObject>(address) is GameObjectPool pool))
            {
                return null;
            }

            while (pool.Count != 0)
            {
                GameObject instance = pool.Get();
                InstanceRecord record = runtime.GetInstanceRecord(instance);
                record.IdleSince = -1;
                if (instance != null)
                {
                    record.BorrowVersion++;
                    record.State = InstanceState.Borrowed;
                    return record;
                }

                // 轮转扫描仍负责确认死亡并扣减 Prefab 引用。
                record.State = InstanceState.Destroying;
            }

            return null;
        }

        private void ScanInstances(int budget)
        {
            int scanCount = Math.Min(runtime.LiveInstanceCount, budget);
            for (int index = 0; index < scanCount; index++)
            {
                InstanceRecord record = runtime.GetNextInstanceRecord();
                if (record.Instance == null)
                {
                    poolManager.RemoveFromPool(record);
                    runtime.ConfirmDestroyedInstance(record, CurrentTime);
                    recycleFactory.Release(record);
                }
                else if (isStopping)
                {
                    BeginDestroy(record);
                }
            }
        }

        private void EvictIdleEntries(int budget)
        {
            int checkCount = Math.Min(entries.Count, budget);
            for (int index = 0; index < checkCount; index++)
            {
                if (entryCursor == null)
                {
                    entryCursor = entries.First;
                }

                LinkedListNode<IResourceReference> current = entryCursor;
                entryCursor = current.Next;
                IResourceReference entry = current.Value;
                if (entry is PrefabEntry prefab)
                {
                    if (!CanEvict(entry, prefab.Handle, prefab.IdleSince, PrefabIdleSeconds))
                    {
                        continue;
                    }

                    entry.Release();
                    runtime.UnregisterPrefabEntry(prefab);
                    entries.Remove(current);
                    recycleFactory.Release(prefab);
                }
                else
                {
                    var asset = (AssetEntry)entry;
                    if (!CanEvict(entry, asset.Handle, asset.IdleSince, AssetIdleSeconds))
                    {
                        continue;
                    }

                    entry.Release();
                    assetEntries.Remove(asset.Key);
                    entries.Remove(current);
                }
            }
        }

        private bool CanEvict(IResourceReference entry, AsyncOperationHandle handle, double idleSince, float idleTimeout)
        {
            return handle.IsDone && entry.RefCount == 0 && !pendingRequests.ContainsKey(entry) &&
                (isStopping || handle.Status == AsyncOperationStatus.Failed || CurrentTime - idleSince >= idleTimeout);
        }
    }
}
