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
        private void InitializeRoots(Transform root)
        {
            poolRoot = new GameObject("Idle instances").transform;
            poolRoot.SetParent(root, false);
            staging = new GameObject("Inactive staging").transform;
            staging.SetParent(root, false);
            staging.gameObject.SetActive(false);
        }

        private void EnsureRunning()
        {
            if (runtime == null)
            {
                throw new InvalidOperationException("ResourceManager has not been initialized.");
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
            if (runtime == null)
            {
                return;
            }

            int count = Math.Min(configuredCount, GetPoolCapacity(address));
            if (count > 0)
            {
                Prewarm(address, count);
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

        private AsyncOperationHandle GetOrLoadResource<TAsset>((string Address, Type AssetType) key, out bool cached)
            where TAsset : UObject
        {
            cached = runtime.TryGetHandle(key, out AsyncOperationHandle handle);
            if (cached)
            {
                return handle;
            }

            // Provider 和异常处理器可能在 LoadAssetAsync 返回前同步重入。
            // SDK 的操作缓存跨运行时共享；同键重入先排队，不在启动窗口再次访问 SDK。
            ResourceRuntime source = runtime;
            if (IsPreviousLoadAlive(key) || !startingLoads.Add(key))
            {
                return default;
            }

            bool registered = false;
            try
            {
                handle = StartLoad<TAsset>(key.Address);
                if (!ReferenceEquals(source, runtime))
                {
                    return default;
                }

                source.RegisterResource(key, handle, CurrentTime);
                registered = true;
                return handle;
            }
            finally
            {
                if (!registered && handle.IsValid())
                {
                    ReleasePreviousLoad(key, handle);
                }
                else
                {
                    startingLoads.Remove(key);
                }
            }
        }

        /// <summary>旧服务归还句柄后，SDK 仍可能持有加载中、回调中或延迟派发的操作。</summary>
        private void ReleasePreviousLoad((string Address, Type AssetType) key, AsyncOperationHandle handle)
        {
            try
            {
                Addressables.Release(handle);
            }
            finally
            {
                startingLoads.Remove(key);
            }

            // 只留版本凭证，不 Acquire、不再订阅 Completed（会加引用）。
            if (handle.IsValid())
            {
                retiringLoads.Add((key, handle, handle.IsDone ? (int?)Time.frameCount : null));
            }
        }

        /// <summary>已归还的操作只隔离到加载及 SDK 延迟回调收尾，不等其他持有者释放。</summary>
        private void PruneRetiringLoads()
        {
            for (int i = retiringLoads.Count - 1; i >= 0; i--)
            {
                var previous = retiringLoads[i];
                if (!previous.Handle.IsValid())
                {
                    retiringLoads.RemoveAt(i);
                    continue;
                }

                if (!previous.Handle.IsDone)
                {
                    continue;
                }

                // 可能在本帧 SDK 更新之后才完成。留出下一完整帧；同帧重入 Tick 不推进。
                if (!previous.CompletedFrame.HasValue)
                {
                    previous.CompletedFrame = Time.frameCount;
                    retiringLoads[i] = previous;
                }
                else if (unchecked(Time.frameCount - previous.CompletedFrame.Value) > 1)
                {
                    retiringLoads.RemoveAt(i);
                }
            }
        }

        private bool IsPreviousLoadAlive((string Address, Type AssetType) key)
        {
            // SDK 的 Destroyed 事件也早于 Provider.Release 和移出缓存，回调内仍可能重入。
            foreach (var previous in retiringLoads)
            {
                if (previous.Key == key && previous.Handle.IsValid())
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>通过 Addressables 的完成回调继续请求，并保护共享句柄直到交付或取消处理结束。</summary>
        private RequestHandle BeginLoad<TAsset, T>(
            (string Address, Type AssetType) key, UObject owner,
            Action<Request, AsyncOperationHandle> onLoaded, Action<Result<T>> callback) where TAsset : UObject
        {
            ResourceRuntime source = runtime;
            AsyncOperationHandle handle = GetOrLoadResource<TAsset>(key, out bool cached);
            if (!ReferenceEquals(source, runtime))
            {
                return default;
            }

            Request request = BorrowRequest(owner);
            long version = request.Version;
            if (!pendingRequests.TryGetValue(key, out HashSet<Request> requests))
            {
                requests = new HashSet<Request>();
                pendingRequests.Add(key, requests);
            }

            request.IsProtected = true;
            requests.Add(request);
            try
            {
                void Complete(AsyncOperationHandle<TAsset> _) => Process(false);
                void Retry() => Process(true);

                void Process(bool retry)
                {
                    if (!request.IsCurrent(version))
                    {
                        return;
                    }

                    if (retry && request.IsValid && (startingLoads.Contains(key) || IsPreviousLoadAlive(key)))
                    {
                        deferredRetries.Enqueue(Retry);
                        return;
                    }

                    // 收齐原批次的完成事件后才替换失败句柄；同批后续重试共享新句柄。
                    if (retry && request.IsValid && runtime.TryGetHandle(key, out AsyncOperationHandle current) &&
                        current.Equals(handle))
                    {
                        foreach (Request other in requests)
                        {
                            if (other.IsProcessing || other.DetachLoadCompletion != null)
                            {
                                deferredRetries.Enqueue(Retry);
                                return;
                            }
                        }
                    }

                    request.DetachLoadCompletion = null;
                    request.IsProcessing = true;
                    try
                    {
                        if (runtime == null || !request.IsValid)
                        {
                            request.Finish();
                        }
                        else if (!retry)
                        {
                            onLoaded(request, handle);
                        }
                        else
                        {
                            if (runtime.TryTakeFailedResource(key, handle))
                            {
                                Addressables.Release(handle);
                            }

                            // 底层释放或重新加载时，异常上报可能重入取消或关闭。
                            if (request.IsValid)
                            {
                                handle = GetOrLoadResource<TAsset>(key, out _);
                            }

                            if (request.IsValid)
                            {
                                Subscribe();
                            }
                            else
                            {
                                request.Finish();
                            }
                        }
                    }
                    catch (Exception exception)
                    {
                        ExceptionService.Instance.Report(exception);
                        DeliverResult(request, callback, new Result<T>(default, exception));
                    }
                    finally
                    {
                        request.IsProcessing = false;
                        if (request.IsDone)
                        {
                            ReleaseRequestProtection(key, request);
                            TryReturnRequest(request);
                        }
                    }
                }

                void Subscribe()
                {
                    // 1.21.21 的非泛型 Completed 增删各自包装委托，关闭时无法匹配。
                    AsyncOperationHandle<TAsset> load = handle.Convert<TAsset>();
                    Action<AsyncOperationHandle<TAsset>> completed = Complete;
                    request.DetachLoadCompletion = () => load.Completed -= completed;
                    load.Completed += completed;
                }

                // 启动中还没有句柄；已失败的句柄也不能直接续订，否则会在原派发中重放旧错误。
                if (!handle.IsValid() || (cached && handle.IsDone &&
                    (handle.Status == AsyncOperationStatus.Failed || handle.Result as TAsset == null)))
                {
                    deferredRetries.Enqueue(Retry);
                }
                else
                {
                    Subscribe();
                }
            }
            catch
            {
                request.DetachLoadCompletion = null;
                request.Finish();
                request.IsProtected = false;
                ReleaseRequestProtection(key, request);
                TryReturnRequest(request);
                throw;
            }

            return new RequestHandle(request, version);
        }

        private Request BorrowRequest(UObject owner)
        {
            Request request = requestPool.Get() ?? new Request();
            request.Begin(owner);
            return request;
        }

        private void TryReturnRequest(Request request)
        {
            if (request == null || request.IsReturned || request.IsProcessing ||
                request.IsProtected || !request.IsDone)
            {
                return;
            }

            request.ClearForPool();
            requestPool.Put(request);
        }

        private void ReleaseRequestProtection((string Address, Type AssetType) key, Request request)
        {
            // 完成回调可能在服务释放后才返回，同键的新请求继续保持保护。
            if (pendingRequests.TryGetValue(key, out HashSet<Request> requests) &&
                requests.Remove(request) && requests.Count == 0)
            {
                pendingRequests.Remove(key);
            }

            request.IsProtected = false;
        }

        private Exception GetLoadError<TAsset>(AsyncOperationHandle handle, string address, out TAsset asset)
            where TAsset : UObject
        {
            asset = handle.Status == AsyncOperationStatus.Succeeded ? handle.Result as TAsset : null;
            if (asset != null)
            {
                return null;
            }

            Exception error = handle.OperationException;
            if (error == null)
            {
                error = new InvalidOperationException("Wrong or null asset at " + address);
                ExceptionService.Instance.Report(error);
            }
            else if (UnityEngine.ResourceManagement.ResourceManager.ExceptionHandler == null)
            {
                // 有处理器时，Addressables 已在共享加载失败时报告过该异常。
                ExceptionService.Instance.Report(error);
            }

            return error;
        }

        private void CompleteSpawn(
            Request pendingRequest, string address, AsyncOperationHandle handle,
            Action<Result<SpawnedInstance>> callback, bool activateOnDelivery)
        {
            Exception error = GetLoadError(handle, address, out GameObject prefab);
            if (error != null)
            {
                DeliverResult(pendingRequest, callback, new Result<SpawnedInstance>(default, error));
                return;
            }

            GameObject instance = null;
            try
            {
                instance = TakePooledInstance(address);
                if (instance == null)
                {
                    CreateInstance(address, prefab);
                    instance = TakePooledInstance(address);
                    if (instance == null)
                    {
                        throw new InvalidOperationException("The new pooled instance is unavailable.");
                    }
                }

                SpawnedInstance value = BorrowInstanceForDelivery(instance, activateOnDelivery);
                // 激活时的业务回调可能取消请求或关闭服务，交付前必须再次确认。
                if (!pendingRequest.IsValid || runtime == null)
                {
                    BeginDestroy(runtime, instance);
                    pendingRequest.Finish();
                    return;
                }

                if (value.GameObject == null)
                {
                    InvalidOperationException exception = new InvalidOperationException(
                        (activateOnDelivery ? "The spawned instance is unavailable after activation: " :
                            "The spawned inactive instance is unavailable: ") + address);
                    BeginDestroy(runtime, instance);
                    ExceptionService.Instance.Report(exception);
                    DeliverResult(pendingRequest, callback, new Result<SpawnedInstance>(default, exception));
                    return;
                }

                if (!activateOnDelivery)
                {
                    // 另一条借用路径可能改过同一池实例的根姿态；FX 从美术原始局部姿态装配。
                    Transform source = prefab.transform;
                    Transform root = value.GameObject.transform;
                    root.localPosition = source.localPosition;
                    root.localRotation = source.localRotation;
                    root.localScale = source.localScale;
                }

                DeliverResult(pendingRequest, callback, new Result<SpawnedInstance>(value));
            }
            catch (Exception exception)
            {
                BeginDestroy(runtime, instance);
                ExceptionService.Instance.Report(exception);
                DeliverResult(pendingRequest, callback, new Result<SpawnedInstance>(default, exception));
            }
        }

        private void CompleteAssetLoad<TAsset>(
            Request pendingRequest, (string Address, Type AssetType) key,
            AsyncOperationHandle handle, Action<Result<TAsset>> callback)
            where TAsset : UObject
        {
            Exception error = GetLoadError(handle, key.Address, out TAsset value);
            if (error != null)
            {
                DeliverResult(pendingRequest, callback, new Result<TAsset>(null, error));
                return;
            }

            runtime.RegisterAssetDelivery(key, value);
            DeliverResult(pendingRequest, callback, new Result<TAsset>(value));
        }

        private void BeginPrewarm(
            Request request, (string Address, Type AssetType) key, AsyncOperationHandle handle,
            int count, Action<Result<int>> callback)
        {
            Exception error = GetLoadError(handle, key.Address, out GameObject prefab);
            if (error != null || count == 0)
            {
                DeliverResult(request, callback, new Result<int>(0, error));
                return;
            }

            prewarmRequests.Enqueue(new PrewarmRequest(request, key, prefab, count, callback));
        }

        private void AdvancePrewarms()
        {
            // 每个已就绪的预热请求每帧最多创建一个实例。
            int count = prewarmRequests.Count;
            for (int index = 0; index < count && prewarmRequests.Count != 0; index++)
            {
                PrewarmRequest prewarm = prewarmRequests.Dequeue();
                Request request = prewarm.Request;
                long version = request.Version;
                if (!request.IsCurrent(version))
                {
                    request.Finish();
                    ReleaseRequestProtection(prewarm.Key, request);
                    TryReturnRequest(request);
                    continue;
                }

                request.IsProcessing = true;
                try
                {
                    if (runtime == null || !request.IsValid)
                    {
                        request.Finish();
                    }
                    else
                    {
                        CreateInstance(prewarm.Key.Address, prewarm.Prefab);
                        prewarm.CompletedCount++;
                        if (!request.IsCurrent(version) || !request.IsValid)
                        {
                            request.Finish();
                        }
                        else if (prewarm.CompletedCount == prewarm.Count)
                        {
                            DeliverResult(request, prewarm.Callback, new Result<int>(prewarm.CompletedCount));
                        }
                    }
                }
                catch (Exception exception)
                {
                    ExceptionService.Instance.Report(exception);
                    DeliverResult(request, prewarm.Callback, new Result<int>(prewarm.CompletedCount, exception));
                }
                finally
                {
                    request.IsProcessing = false;
                    if (request.IsDone)
                    {
                        ReleaseRequestProtection(prewarm.Key, request);
                        TryReturnRequest(request);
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
            internal (string Address, Type AssetType) Key { get; }
            internal GameObject Prefab { get; }
            internal int Count { get; }
            internal Action<Result<int>> Callback { get; }
            internal int CompletedCount { get; set; }

            internal PrewarmRequest(
                Request request, (string Address, Type AssetType) key, GameObject prefab, int count, Action<Result<int>> callback)
            {
                Request = request;
                Key = key;
                Prefab = prefab;
                Count = count;
                Callback = callback;
            }
        }

        private void DeliverResult<TAsset>(Request request, Action<Result<TAsset>> callback, Result<TAsset> result)
        {
            bool canDeliver = runtime != null && !request.IsDone && request.IsValid;
            request.Finish();
            if (!canDeliver)
            {
                return;
            }

            // 回调返回后才撤销请求保护，防止业务重入时提前释放句柄。
            try
            {
                callback?.Invoke(result);
            }
            catch (Exception exception)
            {
                ExceptionService.Instance.Report(exception);
            }
        }

        private void CreateInstance(string address, GameObject prefab)
        {
            GameObjectPool pool = GetOrCreateGameObjectPool(address);
            GameObject instanceObject = UObject.Instantiate(prefab, staging, false);
            try
            {
                EnsureRunning();
                runtime.RegisterInstance(address, instanceObject);
            }
            catch
            {
                SubmitDestroy(instanceObject);
                throw;
            }

            try
            {
                // 在暂存根下先关闭实例，首次预热不会触发业务激活回调。
                instanceObject.SetActive(false);
                instanceObject.transform.SetParent(poolRoot, false);
                if (runtime == null || instanceObject == null)
                {
                    throw new InvalidOperationException("The instance could not finish initialization.");
                }

                PutIdleInstance(pool, instanceObject);
            }
            catch
            {
                BeginDestroy(runtime, instanceObject);
                throw;
            }
        }

        private SpawnedInstance BorrowInstanceForDelivery(GameObject instance, bool activateOnDelivery)
        {
            SpawnedInstance borrowed = runtime.BorrowInstance(instance);
            if (!activateOnDelivery && instance.activeSelf)
            {
                instance.SetActive(false);
            }

            instance.transform.SetParent(null, false);
            if (runtime == null)
            {
                return default;
            }

            // 仅解除父子关系仍可能留在持久化场景，借出时需要明确移入业务场景。
            SceneManager.MoveGameObjectToScene(instance, SceneManager.GetActiveScene());
            if (activateOnDelivery)
            {
                instance.SetActive(true);
            }

            return borrowed;
        }

        private GameObjectPool GetOrCreateGameObjectPool(string address)
        {
            if (!resourcePools.TryGetValue(address, out GameObjectPool pool))
            {
                pool = new GameObjectPool(address, DefaultPoolCapacity)
                {
                    IdleSeconds = DefaultPoolInstanceIdleSeconds
                };
                poolManager.RegisterPool(pool);
                resourcePools.Add(address, pool);
                poolCleanupOrder.Add(pool);
            }

            return pool;
        }

        private int GetPoolCapacity(string address)
        {
            return resourcePools.TryGetValue(address, out GameObjectPool pool) ? pool.Capacity : DefaultPoolCapacity;
        }

        private void ReleaseOwnedPools(ResourceRuntime owner)
        {
            foreach (GameObjectPool pool in poolCleanupOrder)
            {
                pool.Release();
                SubmitPendingPoolReleases(owner, pool);
            }

            poolManager.ReleaseAndUnregisterPools(resourcePools.Values);
            resourcePools.Clear();
            poolCleanupOrder.Clear();
        }

        private void PutIdleInstance(GameObjectPool pool, GameObject instance)
        {
            pool.Put(instance);
            runtime.MarkInstancePooled(instance);
        }

        private void SubmitPendingPoolReleases(ResourceRuntime owner, GameObjectPool pool)
        {
            while (pool.TryTakePendingRelease(out GameObject instance))
            {
                BeginDestroy(owner, instance);
            }
        }

        /// <summary>每帧轮转检查资源池，显式摘除的节点在所属池内优先处理。</summary>
        private void ProcessPoolCleanup()
        {
            int poolCount = poolCleanupOrder.Count;
            int frame = Time.frameCount;
            if (poolCount == 0 || lastPoolCleanupFrame == frame)
            {
                return;
            }

            lastPoolCleanupFrame = frame;
            double cutoff = CurrentTime;
            int checksWithoutRelease = 0;
            for (int step = 0; step < DestroyBudget && checksWithoutRelease < poolCount; step++)
            {
                GameObjectPool pool = poolCleanupOrder[poolCleanupIndex];
                poolCleanupIndex = (poolCleanupIndex + 1) % poolCount;
                if (pool.TryTakePendingRelease(out GameObject instance) || pool.TryTakeEvictable(cutoff, out instance))
                {
                    BeginDestroy(runtime, instance);
                    checksWithoutRelease = 0;
                }
                else
                {
                    checksWithoutRelease++;
                }
            }
        }

        private void RemoveFromPool(string pooledAddress, GameObject instance)
        {
            if (pooledAddress != null)
            {
                resourcePools[pooledAddress].Remove(instance);
            }
        }

        private void BeginDestroy(ResourceRuntime owner, GameObject instance)
        {
            if (owner != null && owner.TryMarkInstanceDestroying(instance, out string pooledAddress))
            {
                RemoveFromPool(pooledAddress, instance);
                SubmitDestroy(instance);
            }
        }

        private static void SubmitDestroy(GameObject instance)
        {
            if (instance != null)
            {
                UObject.Destroy(instance);
            }
        }

        /// <summary>由应用在 Unity 主线程每帧调用，推进预热、空闲池清理、销毁确认和资源回收。</summary>
        public void Tick()
        {
            if (runtime == null)
            {
                return;
            }

            if (retiringLoads.Count != 0)
            {
                PruneRetiringLoads();
            }

            // 只处理进入本轮前已排队的调用方重试，不自动重试，也不依赖资源轮扫预算。
            ResourceRuntime source = runtime;
            int retries = deferredRetries.Count;
            for (int index = 0; index < retries && deferredRetries.Count != 0; index++)
            {
                deferredRetries.Dequeue().Invoke();
                if (!ReferenceEquals(source, runtime))
                {
                    return;
                }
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
            if (runtime == null)
            {
                return;
            }

            ProcessPoolCleanup();
            ScanInstances(ScanBudget);
            EvictIdleEntries(EntryBudget);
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

        private GameObject TakePooledInstance(string address)
        {
            return resourcePools.TryGetValue(address, out GameObjectPool pool) ? pool.Get() : null;
        }

        private void ScanInstances(int budget)
        {
            int scanCount = Math.Min(runtime.LiveInstanceCount, budget);
            for (int index = 0; index < scanCount; index++)
            {
                GameObject instance = runtime.GetNextInstance();
                if (instance == null)
                {
                    string pooledAddress = runtime.ConfirmDestroyedInstance(instance, CurrentTime);
                    RemoveFromPool(pooledAddress, instance);
                }
            }
        }

        private void EvictIdleEntries(int budget)
        {
            int checkCount = Math.Min(runtime.ResourceCount, budget);
            for (int index = 0; index < checkCount && runtime != null; index++)
            {
                if (runtime.TryTakeEvictableResource(
                    CurrentTime, PrefabIdleSeconds, AssetIdleSeconds, hasPendingRequests, out AsyncOperationHandle handle))
                {
                    Addressables.Release(handle);
                }
            }
        }
    }
}
