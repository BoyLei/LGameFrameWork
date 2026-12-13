#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using AddressableResources;
using LGame.Game.Entities;
using LGame.Game.Views;
using LGameFramework.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.TestTools;
using UObject = UnityEngine.Object;

namespace LGame.Game.Tests
{
    /// <summary>用临时 Prefab 和可控制时序的加载器验证实体业务退出与真实实例归还。</summary>
    public sealed class EntitySessionTests
    {
        private const string ViewAddress = "entity-session-tests/view";
        private const string PendingAddress = "entity-session-tests/pending";
        private const string InvalidViewAddress = "entity-session-tests/invalid-view";
        private const string TextAssetAddress = "entity-session-tests/text-asset";
        private const string ReuseAddress = "entity-session-tests/reuse";

        private string assetFolder;
        private string previousRuntimePath;
        private bool hadRuntimePath;
        private GameObject viewPrefab;
        private AsyncOperationHandle<IResourceLocator> initialization;
        private ResourceLocationMap pendingLocator;
        private PendingPrefabProvider pendingProvider;
        private ResourceLocationMap reuseLocator;
        private PendingPrefabProvider reuseProvider;
        private ResourceLocationMap textAssetLocator;
        private PendingTextAssetProvider textAssetProvider;
        private GameObject host;
        private ResourceManager resources;
        private PoolManager pools;
        private RecycleFactory recycling;
        private EntitySession session;
        private ClientEntityIdAllocator clientIds;
        private ViewFactory standaloneViews;

        [OneTimeSetUp]
        public void CreateTestAssets()
        {
            hadRuntimePath = PlayerPrefs.HasKey(Addressables.kAddressablesRuntimeDataPath);
            previousRuntimePath = PlayerPrefs.GetString(Addressables.kAddressablesRuntimeDataPath);

            string folderName = "EntitySessionTests-" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", folderName);
            assetFolder = "Assets/" + folderName;

            AddressableAssetSettings settings = AddressableAssetSettings.Create(assetFolder, "TestSettings", true, true);
            viewPrefab = CreatePrefab(settings, "EntityView", ViewAddress, true);
            CreatePrefab(settings, "NoEntityView", InvalidViewAddress, false);
            AssetDatabase.SaveAssets();
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(settings));
            PlayerPrefs.SetString(Addressables.kAddressablesRuntimeDataPath, "GUID:" + guid);
        }

        [UnitySetUp]
        public IEnumerator StartServices()
        {
            if (!initialization.IsValid())
            {
                initialization = Addressables.InitializeAsync(false);
                yield return WaitFor(() => initialization.IsDone, "Addressables 初始化未完成");
                Assert.That(initialization.Status, Is.EqualTo(AsyncOperationStatus.Succeeded));
            }

            pendingProvider = new PendingPrefabProvider();
            Addressables.ResourceManager.ResourceProviders.Add(pendingProvider);
            pendingLocator = new ResourceLocationMap(nameof(EntitySessionTests));
            pendingLocator.Add(PendingAddress, new ResourceLocationBase(
                PendingAddress, PendingAddress, pendingProvider.ProviderId, typeof(GameObject)));
            Addressables.AddResourceLocator(pendingLocator);

            reuseProvider = new PendingPrefabProvider();
            Addressables.ResourceManager.ResourceProviders.Add(reuseProvider);
            reuseLocator = new ResourceLocationMap(nameof(EntitySessionTests) + "-reuse");
            reuseLocator.Add(ReuseAddress, new ResourceLocationBase(
                ReuseAddress, ReuseAddress, reuseProvider.ProviderId, typeof(GameObject)));
            Addressables.AddResourceLocator(reuseLocator);

            textAssetProvider = new PendingTextAssetProvider();
            Addressables.ResourceManager.ResourceProviders.Add(textAssetProvider);
            textAssetLocator = new ResourceLocationMap(nameof(EntitySessionTests) + "-text");
            textAssetLocator.Add(TextAssetAddress, new ResourceLocationBase(
                TextAssetAddress, TextAssetAddress, textAssetProvider.ProviderId, typeof(TextAsset)));
            Addressables.AddResourceLocator(textAssetLocator);

            host = new GameObject("Entity session test host");
            recycling = RecycleFactory.Init(Debug.LogException);
            pools = PoolManager.Init(8);
            resources = ResourceManager.Init(host.transform, new ResourceConfiguration(60f, 60f, 60f, 4, 8, 8, 8));
            clientIds = new ClientEntityIdAllocator();
            session = new EntitySession(resources, recycling);
        }

        [UnityTearDown]
        public IEnumerator StopServices()
        {
            session?.Close();
            standaloneViews?.Close();
            if (pendingProvider != null && pendingProvider.HasPending)
            {
                pendingProvider.Deliver(viewPrefab);
            }

            if (reuseProvider != null && reuseProvider.HasPending)
            {
                reuseProvider.Deliver(viewPrefab);
            }

            if (textAssetProvider != null && textAssetProvider.HasPending)
            {
                textAssetProvider.Complete(new TextAsset(string.Empty));
            }

            resources?.Release();
            pools?.Release();
            recycling?.Release();
            if (pendingLocator != null)
            {
                Addressables.RemoveResourceLocator(pendingLocator);
            }

            if (textAssetLocator != null)
            {
                Addressables.RemoveResourceLocator(textAssetLocator);
            }

            if (reuseLocator != null)
            {
                Addressables.RemoveResourceLocator(reuseLocator);
            }

            if (pendingProvider != null)
            {
                Addressables.ResourceManager.ResourceProviders.Remove(pendingProvider);
            }

            if (reuseProvider != null)
            {
                Addressables.ResourceManager.ResourceProviders.Remove(reuseProvider);
            }

            if (textAssetProvider != null)
            {
                Addressables.ResourceManager.ResourceProviders.Remove(textAssetProvider);
            }

            if (host != null)
            {
                UObject.Destroy(host);
            }

            yield return null;
        }

        [OneTimeTearDown]
        public void RemoveTestAssets()
        {
            if (initialization.IsValid())
            {
                if (initialization.Result != null)
                {
                    Addressables.RemoveResourceLocator(initialization.Result);
                }

                Addressables.Release(initialization);
            }

            if (hadRuntimePath)
            {
                PlayerPrefs.SetString(Addressables.kAddressablesRuntimeDataPath, previousRuntimePath);
            }
            else
            {
                PlayerPrefs.DeleteKey(Addressables.kAddressablesRuntimeDataPath);
            }

            if (assetFolder != null)
            {
                AssetDatabase.DeleteAsset(assetFolder);
            }
        }

        [UnityTest]
        public IEnumerator BindsPrefabAndReturnsTheUnboundInstanceOnRetirement()
        {
            Vector3 position = new Vector3(4f, 2f, -1f);
            const long id = 1001;
            session.Create<SessionTestEntity>(id, position);
            Assert.That(session.TryGet(id, out _), Is.True);
            Assert.That(FindView(id), Is.Null);

            session.RequestView(id, ViewAddress);
            yield return WaitFor(() => FindView(id) != null, "实体 View 未完成绑定");
            EntityView view = FindView(id);
            Assert.That(view.transform.position, Is.EqualTo(position));

            Assert.That(session.Retire(id), Is.True);
            Assert.That(session.TryGet(id, out _), Is.False);
            Assert.That(view.IsBound, Is.False);
            Assert.That(view.EntityId, Is.Zero);
            Assert.That(view.gameObject.activeSelf, Is.False);
            Assert.That(resources.TrySpawn(ViewAddress, out SpawnedInstance borrowed), Is.True);
            try
            {
                Assert.That(borrowed.GameObject, Is.SameAs(view.gameObject));
            }
            finally
            {
                resources.Recycle(borrowed);
            }
        }

        [UnityTest]
        public IEnumerator ServerAndClientEntitiesBindViewsAndZeroIsRejected()
        {
            Vector3 serverPosition = new Vector3(1f, 2f, 3f);
            Vector3 clientPosition = new Vector3(-4f, 5f, 6f);
            const long serverId = 7001;
            session.Create<SessionTestEntity>(serverId, serverPosition);
            long clientId = clientIds.Allocate();
            Assert.That(clientId, Is.LessThan(0));
            session.Create<SessionTestEntity>(clientId, clientPosition);

            Assert.Throws<ArgumentOutOfRangeException>(() => session.Create<SessionTestEntity>(0, Vector3.zero));

            session.RequestView(serverId, ViewAddress);
            session.RequestView(clientId, ViewAddress);
            yield return WaitFor(
                () => FindView(serverId) != null && FindView(clientId) != null,
                "服务器或客户端本地实体的 View 未完成绑定");

            Assert.That(FindView(serverId).transform.position, Is.EqualTo(serverPosition));
            Assert.That(FindView(clientId).transform.position, Is.EqualTo(clientPosition));
        }

        [UnityTest]
        public IEnumerator LateLoadDoesNotBindToAReusedEntity()
        {
            Entity oldEntity = session.Create<SessionTestEntity>(2001, Vector3.zero);
            long oldId = oldEntity.EntityId;
            session.RequestView(oldId, PendingAddress);
            yield return WaitFor(() => pendingProvider.HasPending, "未进入可控制的加载状态");

            Assert.That(session.Retire(oldId), Is.True);
            recycling.ProcessPendingRecycles(Debug.LogException);
            Entity reused = session.Create<SessionTestEntity>(2002, Vector3.one);
            Assert.That(reused, Is.SameAs(oldEntity));
            Assert.That(reused.EntityId, Is.Not.EqualTo(oldId));

            // 先完成旧请求的底层加载，再让仍活动的新实体获得表现。
            pendingProvider.Deliver(viewPrefab);
            session.RequestView(reused.EntityId, ViewAddress);
            yield return WaitFor(() => FindView(reused.EntityId) != null, "新实体的 View 未完成绑定");
            Assert.That(FindView(oldId), Is.Null);
            Assert.That(resources.TrySpawn(PendingAddress, out _), Is.False);
        }

        [UnityTest]
        public IEnumerator MissingViewComponentReturnsInstanceAndAllowsRetry()
        {
            const long id = 3001;
            session.Create<SessionTestEntity>(id, Vector3.zero);
            LogAssert.Expect(LogType.Exception, new Regex("The spawned prefab has no EntityView component"));
            session.RequestView(id, InvalidViewAddress);

            SpawnedInstance returned = default;
            yield return WaitFor(
                () => resources.TrySpawn(InvalidViewAddress, out returned), "缺少组件的实例未被归还");
            resources.Recycle(returned);
            Assert.That(session.TryGet(id, out _), Is.True);

            session.RequestView(id, ViewAddress);
            yield return WaitFor(() => FindView(id) != null, "失败后未能重新绑定 View");
        }

        [UnityTest]
        public IEnumerator CloseReleasesBoundViewAndCancelsPendingLoad()
        {
            const long boundId = 4001;
            const long pendingId = 4002;
            session.Create<SessionTestEntity>(boundId, Vector3.zero);
            session.Create<SessionTestEntity>(pendingId, Vector3.one);
            session.RequestView(boundId, ViewAddress);
            session.RequestView(pendingId, PendingAddress);
            yield return WaitFor(
                () => FindView(boundId) != null && pendingProvider.HasPending, "未同时准备好绑定和在途 View");
            EntityView view = FindView(boundId);

            session.Close();
            pendingProvider.Deliver(viewPrefab);
            yield return null;
            yield return null;

            Assert.That(session.TryGet(boundId, out _), Is.False);
            Assert.That(session.TryGet(pendingId, out _), Is.False);
            Assert.That(view.IsBound, Is.False);
            Assert.That(view.gameObject.activeSelf, Is.False);
            Assert.That(FindView(pendingId), Is.Null);
            Assert.That(resources.TrySpawn(PendingAddress, out _), Is.False);
            Assert.Throws<InvalidOperationException>(() => session.Create<SessionTestEntity>(4003, Vector3.zero));
            session.Close();
        }

        [UnityTest]
        public IEnumerator CancelledSharedSpawnDoesNotInvokeItsCallback()
        {
            int cancelledCallbacks = 0;
            int deliveredCallbacks = 0;
            Result<SpawnedInstance> delivered = default;

            RequestHandle cancelled = resources.Spawn(PendingAddress, _ => cancelledCallbacks++);
            RequestHandle waiting = resources.Spawn(PendingAddress, result =>
            {
                deliveredCallbacks++;
                delivered = result;
            });

            Assert.That(pendingProvider.HasPending, Is.True);
            cancelled.Cancel();

            pendingProvider.Deliver(viewPrefab);
            yield return WaitFor(() => deliveredCallbacks == 1, "共用加载的第二个请求未收到交付");
            yield return null;

            Assert.That(cancelled.IsDone, Is.True);
            Assert.That(cancelledCallbacks, Is.Zero);
            Assert.That(waiting.IsDone, Is.True);
            Assert.That(deliveredCallbacks, Is.EqualTo(1));
            Assert.That(delivered.Success, Is.True);
            Assert.That(delivered.Value.GameObject, Is.Not.Null);
            Assert.That(resources.Recycle(delivered.Value), Is.True);
        }

        [UnityTest]
        public IEnumerator FailedSpawnAndAssetLoadReportOnce()
        {
            int spawnCallbacks = 0;
            Result<SpawnedInstance> spawnResult = default;
            // Addressables 自身会以 null 结果登记完成句柄并记录 ArgumentNullException；
            // 随后资源层再报告 GetLoadError 合成的空资源异常。
            LogAssert.Expect(LogType.Exception, new Regex("ArgumentNullException: Value cannot be null"));
            LogAssert.Expect(LogType.Exception, new Regex(Regex.Escape("Wrong or null asset at " + PendingAddress)));
            RequestHandle spawnHandle = resources.Spawn(PendingAddress, result =>
            {
                spawnCallbacks++;
                spawnResult = result;
            });

            Assert.That(pendingProvider.HasPending, Is.True);
            pendingProvider.Deliver(null);
            yield return null;

            Assert.That(spawnHandle.IsDone, Is.True);
            Assert.That(spawnCallbacks, Is.EqualTo(1));
            Assert.That(spawnResult.Success, Is.False);
            Assert.That(spawnResult.Value.GameObject, Is.Null);
            Assert.That(spawnResult.Error, Is.Not.Null);
            Assert.That(spawnResult.Error, Is.TypeOf<InvalidOperationException>());
            StringAssert.Contains("Wrong or null asset at " + PendingAddress, spawnResult.Error.Message);

            int assetCallbacks = 0;
            Result<TextAsset> assetResult = default;
            LogAssert.Expect(LogType.Error, new Regex("controlled text load failure"));
            RequestHandle assetHandle = resources.Load<TextAsset>(TextAssetAddress, result =>
            {
                assetCallbacks++;
                assetResult = result;
            });

            Assert.That(textAssetProvider.HasPending, Is.True);
            textAssetProvider.Fail(new InvalidOperationException("controlled text load failure"));
            yield return null;

            Assert.That(assetHandle.IsDone, Is.True);
            Assert.That(assetCallbacks, Is.EqualTo(1));
            Assert.That(assetResult.Success, Is.False);
            Assert.That(assetResult.Value, Is.Null);
            Assert.That(assetResult.Error, Is.Not.Null);
            StringAssert.Contains("controlled text load failure", assetResult.Error.Message);
        }

        [UnityTest]
        public IEnumerator CloseAfterSkippingDestroyedPoolNodeReleasesBothHandles()
        {
            SpawnedInstance first = default;
            SpawnedInstance second = default;
            resources.Spawn(PendingAddress, result => first = result.Value);
            resources.Spawn(ReuseAddress, result => second = result.Value);
            pendingProvider.Deliver(viewPrefab);
            reuseProvider.Deliver(viewPrefab);
            yield return WaitFor(() => first.GameObject != null && second.GameObject != null, "两个地址均应交付");

            GameObject doomed = first.GameObject;
            UObject.Destroy(doomed);
            Assert.That(resources.Recycle(first), Is.True);
            yield return null;
            Assert.That(doomed == null, Is.True);
            Assert.That(resources.TrySpawn(PendingAddress, out _), Is.False);

            GameObject remaining = second.GameObject;
            Assert.That(remaining != null, Is.True);
            // 这里不能先 Tick：库存已经跳过失效节点，账本还未轮扫确认。
            resources.Release();
            resources.Release();
            yield return null;
            Assert.That(remaining == null, Is.True, "实际对象必须销毁，不能只让实例凭证失效");
            Assert.That(second.GameObject == null, Is.True);
            Assert.That(pendingProvider.ReleaseCount, Is.EqualTo(1));
            Assert.That(reuseProvider.ReleaseCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator FailedWaitersShareOneFreshRetryAndCanCancelSeparately()
        {
            int failures = 0;
            int cancelledCallbacks = 0;
            int freshCallbacks = 0;
            RequestHandle cancelled = default;
            RequestHandle waiting = default;
            TextAsset fresh = new TextAsset("retry");
            void OnFresh(Result<TextAsset> result)
            {
                if (result.Success && result.Value == fresh)
                {
                    freshCallbacks++;
                    resources.Release(result.Value);
                }
            }

            resources.Load<TextAsset>(TextAssetAddress, result =>
            {
                if (!result.Success)
                {
                    failures++;
                    cancelled = resources.Load<TextAsset>(TextAssetAddress, _ => cancelledCallbacks++);
                    resources.Tick(); // 重入不得抢先释放第二个等待者的失败句柄。
                }
            });
            resources.Load<TextAsset>(TextAssetAddress, result =>
            {
                if (!result.Success)
                {
                    failures++;
                    waiting = resources.Load<TextAsset>(TextAssetAddress, OnFresh);
                }
            });

            LogAssert.Expect(LogType.Error, new Regex("retry text failure"));
            textAssetProvider.Fail(new InvalidOperationException("retry text failure"));
            yield return WaitFor(() => failures == 2, "原批次等待者应各收到一次失败");
            Assert.That(textAssetProvider.ProvideCount, Is.EqualTo(1));
            Assert.That(waiting.IsDone, Is.False);
            Assert.That(cancelledCallbacks, Is.Zero);
            cancelled.Cancel();
            RequestHandle extra = resources.Load<TextAsset>(TextAssetAddress, OnFresh);
            resources.Tick();
            Assert.That(textAssetProvider.ProvideCount, Is.EqualTo(2));
            Assert.That(textAssetProvider.HasPending, Is.True);
            textAssetProvider.Complete(fresh);
            yield return WaitFor(() => waiting.IsDone && extra.IsDone, "重试未交付");

            Assert.That(failures, Is.EqualTo(2));
            Assert.That(freshCallbacks, Is.EqualTo(2));
            Assert.That(cancelledCallbacks, Is.Zero);
            Assert.That(resources.Release(fresh), Is.False);
        }

        [UnityTest]
        public IEnumerator CloseBeforeRetryTickSuppressesQueuedReload()
        {
            int callbacks = 0;
            RequestHandle retry = default;
            RequestHandle original = resources.Load<TextAsset>(TextAssetAddress, result =>
            {
                if (!result.Success)
                {
                    retry = resources.Load<TextAsset>(TextAssetAddress, _ => callbacks++);
                }
            });
            LogAssert.Expect(LogType.Error, new Regex("retry before close"));
            textAssetProvider.Fail(new InvalidOperationException("retry before close"));
            yield return WaitFor(() => original.IsDone, "失败请求未交付");
            Assert.That(retry.IsDone, Is.False);
            resources.Release();
            resources = ResourceManager.Init(host.transform, new ResourceConfiguration(60f, 60f, 60f, 4, 8, 8, 8));
            resources.Tick();
            Assert.That(retry.IsDone, Is.True);
            Assert.That(callbacks, Is.Zero);
            Assert.That(textAssetProvider.ProvideCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ProviderReentryJoinsTheRetryAlreadyStarting()
        {
            int failures = 0;
            int successes = 0;
            TextAsset fresh = new TextAsset("new");
            void OnLoaded(Result<TextAsset> result)
            {
                if (result.Success && result.Value == fresh && resources.Release(result.Value))
                {
                    successes++;
                }
            }

            void Retry(Result<TextAsset> result)
            {
                if (!result.Success)
                {
                    failures++;
                    resources.Load<TextAsset>(TextAssetAddress, OnLoaded);
                }
            }

            resources.Load<TextAsset>(TextAssetAddress, Retry);
            resources.Load<TextAsset>(TextAssetAddress, Retry);
            LogAssert.Expect(LogType.Error, new Regex("provider retry failure"));
            textAssetProvider.Fail(new InvalidOperationException("provider retry failure"));
            yield return WaitFor(() => failures == 2, "两个等待者应各收到一次失败");

            textAssetProvider.OnNextProvide = () =>
            {
                resources.Tick();
                resources.Load<TextAsset>(TextAssetAddress, OnLoaded);
            };
            resources.Tick();
            resources.Tick();
            Assert.That(textAssetProvider.ProvideCount, Is.EqualTo(2));
            textAssetProvider.Complete(fresh);
            yield return WaitFor(() => successes == 3, "重入请求和两个重试应共享同一份新结果");
            Assert.That(failures, Is.EqualTo(2));
            Assert.That(resources.Release(fresh), Is.False);
        }

        [UnityTest]
        public IEnumerator ProviderRestartDoesNotRegisterThePreviousHandle()
        {
            int staleCallbacks = 0;
            TextAsset delivered = null;
            RequestHandle next = default;
            textAssetProvider.OnNextProvide = () =>
            {
                next = RestartTextLoad(result => delivered = result.Value);
            };

            RequestHandle previous = resources.Load<TextAsset>(TextAssetAddress, _ => staleCallbacks++);
            resources.Tick();
            Assert.That(textAssetProvider.ProvideCount, Is.EqualTo(1));
            textAssetProvider.Complete(new TextAsset("previous"));
            yield return null;
            Assert.That(previous.IsDone, Is.True);
            yield return CompleteFreshText(next, () => delivered);
            Assert.That(staleCallbacks, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RestartInsideProviderCompletesBeforeFirstSdkUpdate()
        {
            TextAsset delivered = null;
            RequestHandle next = default;
            int stale = 0;
            textAssetProvider.OnNextProvide = () =>
            {
                next = RestartTextLoad(result => delivered = result.Value);
                textAssetProvider.Complete(new TextAsset("previous"));
            };

            RequestHandle previous = resources.Load<TextAsset>(TextAssetAddress, _ => stale++);
            resources.Tick(); // 在 SDK 延迟跟踪回调派发前，不能因 IsDone 而重新命中旧操作。
            yield return CompleteFreshText(next, () => delivered);
            Assert.That(previous.IsDone, Is.True);
            Assert.That(stale, Is.Zero);
            Assert.That(textAssetProvider.ReleaseCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RestartWhilePendingOnlyDelaysTheSameKey()
        {
            TextAsset delivered = null;
            int stale = 0;
            RequestHandle previous = resources.Load<TextAsset>(TextAssetAddress, _ => stale++);
            RequestHandle next = RestartTextLoad(result => delivered = result.Value);
            RequestHandle cancelled = resources.Load<TextAsset>(TextAssetAddress, _ => stale++);
            cancelled.Cancel();
            SpawnedInstance other = default;
            resources.Spawn(ReuseAddress, result => other = result.Value);
            Assert.That(reuseProvider.HasPending, Is.True);
            reuseProvider.Deliver(viewPrefab);
            resources.Tick();
            yield return WaitFor(() => other.GameObject != null, "不相关的地址不应等待旧加载");
            Assert.That(resources.Recycle(other), Is.True);
            Assert.That(next.IsDone, Is.False);
            Assert.That(textAssetProvider.ProvideCount, Is.EqualTo(1));

            textAssetProvider.Complete(new TextAsset("previous"));
            yield return CompleteFreshText(next, () => delivered);
            Assert.That(previous.IsDone && cancelled.IsDone, Is.True);
            Assert.That(stale, Is.Zero);
            Assert.That(textAssetProvider.ReleaseCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RestartInsideSuccessDoesNotReplayTheDeliveredAsset()
        {
            TextAsset delivered = null;
            RequestHandle next = default;
            int callbacks = 0;
            resources.Load<TextAsset>(TextAssetAddress, result =>
            {
                callbacks++;
                resources.Release(result.Value);
                next = RestartTextLoad(fresh => delivered = fresh.Value);
                resources.Tick();
            });

            textAssetProvider.Complete(new TextAsset("previous"));
            yield return CompleteFreshText(next, () => delivered);
            Assert.That(callbacks, Is.EqualTo(1));
            Assert.That(textAssetProvider.ReleaseCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RestartInsideFailureReportReleasesTheOldOperation()
        {
            TextAsset delivered = null;
            RequestHandle next = default;
            int stale = 0;
            RequestHandle previous = resources.Load<TextAsset>(TextAssetAddress, _ => stale++);
            var original = UnityEngine.ResourceManagement.ResourceManager.ExceptionHandler;
            UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle failed = default;
            try
            {
                UnityEngine.ResourceManagement.ResourceManager.ExceptionHandler = (operation, exception) =>
                {
                    failed = operation;
                    next = RestartTextLoad(result => delivered = result.Value);
                    resources.Tick();
                };
                textAssetProvider.Fail(new InvalidOperationException("failure during restart"));
            }
            finally
            {
                UnityEngine.ResourceManagement.ResourceManager.ExceptionHandler = original;
            }

            yield return CompleteFreshText(next, () => delivered);
            Assert.That(previous.IsDone, Is.True);
            Assert.That(stale, Is.Zero);
            Assert.That(failed.IsValid(), Is.False, "旧操作不能残留 SDK 引用");
        }

        [UnityTest]
        public IEnumerator RestartDuringProviderReleaseProtectsLaterKeys()
        {
            SpawnedInstance first = default;
            resources.Spawn(PendingAddress, result => first = result.Value);
            pendingProvider.Deliver(viewPrefab);
            yield return WaitFor(() => first.GameObject != null, "首个 Provider 未交付");
            Assert.That(resources.Recycle(first), Is.True);

            int stale = 0;
            TextAsset delivered = null;
            RequestHandle next = default;
            resources.Load<TextAsset>(TextAssetAddress, _ => stale++);
            pendingProvider.OnRelease = () =>
            {
                next = RestartTextLoad(result => delivered = result.Value);
                resources.Tick();
            };

            resources.Release();
            Assert.That(pendingProvider.ReleaseCount, Is.EqualTo(1));
            Assert.That(next.IsDone, Is.False);
            textAssetProvider.Complete(new TextAsset("previous"));
            yield return CompleteFreshText(next, () => delivered);
            Assert.That(stale, Is.Zero);
            resources.Release();
            Assert.That(textAssetProvider.ReleaseCount, Is.EqualTo(2));
        }

        private RequestHandle RestartTextLoad(Action<Result<TextAsset>> onLoaded)
        {
            resources.Release();
            resources = ResourceManager.Init(host.transform, new ResourceConfiguration(60f, 60f, 60f, 4, 8, 8, 8));
            return resources.Load<TextAsset>(TextAssetAddress, onLoaded);
        }

        private IEnumerator CompleteFreshText(RequestHandle next, Func<TextAsset> delivered)
        {
            yield return WaitFor(() =>
            {
                resources.Tick();
                return textAssetProvider.HasPending || next.IsDone;
            }, "重开后没有发起新的底层加载");
            Assert.That(next.IsDone, Is.False, "新请求提前收到了旧结果");
            Assert.That(textAssetProvider.ProvideCount, Is.EqualTo(2));
            TextAsset fresh = new TextAsset("new");
            textAssetProvider.Complete(fresh);
            yield return WaitFor(() => next.IsDone, "重开后的请求未完成");
            Assert.That(delivered(), Is.SameAs(fresh));
            Assert.That(resources.Release(fresh), Is.True);
        }

        [UnityTest]
        public IEnumerator CancellingDuringFailureLogSuppressesFinalDelivery()
        {
            int callbacks = 0;
            bool cancellationObserved = false;
            RequestHandle handle = resources.Spawn(PendingAddress, _ => callbacks++);

            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (!cancellationObserved && type == LogType.Exception &&
                    condition.Contains(PendingAddress))
                {
                    cancellationObserved = true;
                    handle.Cancel();
                }
            }

            Application.logMessageReceived += OnLog;
            try
            {
                LogAssert.Expect(LogType.Exception, new Regex("ArgumentNullException: Value cannot be null"));
                LogAssert.Expect(LogType.Exception, new Regex(Regex.Escape("Wrong or null asset at " + PendingAddress)));
                pendingProvider.Deliver(null);
                yield return null;
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }

            Assert.That(cancellationObserved, Is.True);
            Assert.That(handle.IsDone, Is.True);
            Assert.That(callbacks, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ReusesBorrowedRequestOnlyAfterOldHandleEnds()
        {
            ClearRequestPool(resources);
            int poolCountInsideFirstCallback = -1;
            int firstCallbacks = 0;
            RequestHandle firstHandle = default;
            firstHandle = resources.Spawn(PendingAddress, result =>
            {
                firstCallbacks++;
                poolCountInsideFirstCallback = RequestPoolCount(resources);
                Assert.That(firstHandle.IsDone, Is.True);
                Assert.That(result.Success, Is.True);
                resources.Recycle(result.Value);
            });

            object firstRequest = GetRequest(firstHandle);
            long firstVersion = GetRequestVersion(firstRequest);
            Assert.That(RequestPoolCount(resources), Is.Zero);

            pendingProvider.Deliver(viewPrefab);
            yield return WaitFor(() => firstCallbacks == 1, "首个请求未完成交付");
            yield return null;

            Assert.That(poolCountInsideFirstCallback, Is.Zero);
            Assert.That(RequestPoolCount(resources), Is.EqualTo(1));
            Assert.That(firstHandle.IsDone, Is.True);

            int secondCallbacks = 0;
            Result<SpawnedInstance> secondResult = default;
            RequestHandle secondHandle = resources.Spawn(ReuseAddress, result =>
            {
                secondCallbacks++;
                secondResult = result;
            });

            object secondRequest = GetRequest(secondHandle);
            Assert.That(secondRequest, Is.SameAs(firstRequest));
            Assert.That(GetRequestVersion(secondRequest), Is.GreaterThan(firstVersion));
            Assert.That(RequestPoolCount(resources), Is.Zero);
            Assert.That(secondHandle.IsDone, Is.False);

            firstHandle.Cancel();
            Assert.That(secondHandle.IsDone, Is.False);

            reuseProvider.Deliver(viewPrefab);
            yield return WaitFor(() => secondCallbacks == 1, "复用后的请求未完成交付");
            yield return null;

            Assert.That(secondResult.Success, Is.True);
            Assert.That(secondResult.Value.GameObject, Is.Not.Null);
            Assert.That(resources.Recycle(secondResult.Value), Is.True);
            Assert.That(secondHandle.IsDone, Is.True);
            Assert.That(firstHandle.IsDone, Is.True);
        }

        [UnityTest]
        public IEnumerator CloseSuppressesInFlightRequestsAndAllowsReinitialization()
        {
            int spawnCallbacks = 0;
            int prewarmCallbacks = 0;
            RequestHandle spawnHandle = resources.Spawn(PendingAddress, _ => spawnCallbacks++);
            RequestHandle prewarmHandle = resources.Prewarm(PendingAddress, 1, _ => prewarmCallbacks++);

            Assert.That(pendingProvider.HasPending, Is.True);
            resources.Release();
            pendingProvider.Deliver(viewPrefab);
            yield return null;
            Assert.That(pendingProvider.ReleaseCount, Is.EqualTo(1));

            Assert.That(spawnCallbacks, Is.Zero);
            Assert.That(prewarmCallbacks, Is.Zero);
            Assert.That(spawnHandle.IsDone, Is.True);
            Assert.That(prewarmHandle.IsDone, Is.True);

            spawnHandle.Cancel();
            prewarmHandle.Cancel();

            resources = ResourceManager.Init(host.transform, new ResourceConfiguration(60f, 60f, 60f, 4, 8, 8, 8));
            int reopenedCallbacks = 0;
            Result<SpawnedInstance> reopened = default;
            RequestHandle reopenedHandle = resources.Spawn(ViewAddress, result =>
            {
                reopenedCallbacks++;
                reopened = result;
            });

            yield return WaitFor(() => reopenedCallbacks == 1, "重新初始化后的请求未完成");
            Assert.That(reopenedHandle.IsDone, Is.True);
            Assert.That(reopened.Success, Is.True);
            Assert.That(reopened.Value.GameObject, Is.Not.Null);
            Assert.That(resources.Recycle(reopened.Value), Is.True);
            Assert.That(spawnCallbacks, Is.Zero);
            Assert.That(prewarmCallbacks, Is.Zero);
        }

        [UnityTest]
        public IEnumerator DeliveryCallbackCanReleaseServiceWithoutDoubleDelivery()
        {
            int callbacks = 0;
            bool recycledAfterRelease = true;
            SpawnedInstance delivered = default;
            RequestHandle handle = default;
            handle = resources.Spawn(PendingAddress, result =>
            {
                callbacks++;
                Assert.That(handle.IsDone, Is.True);
                Assert.That(result.Success, Is.True);
                delivered = result.Value;
                resources.Release();
                recycledAfterRelease = resources.Recycle(result.Value);
            });

            pendingProvider.Deliver(viewPrefab);
            yield return null;

            Assert.That(callbacks, Is.EqualTo(1));
            Assert.That(recycledAfterRelease, Is.False);
            Assert.That(handle.IsDone, Is.True);
            Assert.That(delivered.GameObject == null, Is.True);
        }

        [UnityTest]
        public IEnumerator RetireCancelsPendingViewAndKeepsOnlyBoundInstance()
        {
            const long pendingId = 5001;
            session.Create<SessionTestEntity>(pendingId, Vector3.zero);
            session.RequestView(pendingId, PendingAddress);
            yield return WaitFor(() => pendingProvider.HasPending, "未进入在途 View");
            Assert.That(ActiveViewCount(session), Is.EqualTo(1));

            Assert.That(session.Retire(pendingId), Is.True);
            Assert.That(ActiveViewCount(session), Is.Zero);

            pendingProvider.Deliver(viewPrefab);
            yield return null;
            yield return null;

            Assert.That(FindView(pendingId), Is.Null);
            // 请求在交付前已取消，底层加载完成不会创建实例。
            Assert.That(resources.TrySpawn(PendingAddress, out _), Is.False);

            const long boundId = 6001;
            session.Create<SessionTestEntity>(boundId, Vector3.zero);
            session.RequestView(boundId, ViewAddress);
            yield return WaitFor(() => FindView(boundId) != null, "View 未完成绑定");
            Assert.That(ActiveViewCount(session), Is.EqualTo(1));
            EntityView view = FindView(boundId);

            Assert.That(session.Retire(boundId), Is.True);
            Assert.That(ActiveViewCount(session), Is.Zero);
            Assert.That(view.IsBound, Is.False);
            Assert.That(resources.TrySpawn(ViewAddress, out SpawnedInstance boundInstance), Is.True);
            try
            {
                Assert.That(boundInstance.GameObject, Is.Not.Null);
            }
            finally
            {
                resources.Recycle(boundInstance);
            }
        }

        [UnityTest]
        public IEnumerator ReloadingBoundModelUnbindsBeforeReusingPrefab()
        {
            standaloneViews = new ViewFactory(recycling, Debug.LogException);
            EntityModelView view = standaloneViews.Create<EntityModelView>();
            view.SetResources(resources);
            const long id = 8301;

            view.Load(new EntityViewBinding(id, ViewAddress, new Vector3(1f, 0f, 0f)));
            yield return WaitFor(() => FindView(id) != null, "首次模型未完成绑定");

            view.Load(new EntityViewBinding(id, ViewAddress, new Vector3(2f, 0f, 0f)));
            yield return WaitFor(
                () => FindView(id) != null &&
                      FindView(id).transform.position == new Vector3(2f, 0f, 0f),
                "重载后旧实例未解绑或新绑定未完成");

            Assert.That(FindView(id).IsBound, Is.True);
            Assert.That(standaloneViews.Release(view), Is.True);
            Assert.That(FindView(id), Is.Null);
        }

        [UnityTest]
        public IEnumerator NoEntityPrefabViewLoadsWithoutEntityViewComponent()
        {
            standaloneViews = new ViewFactory(recycling, Debug.LogException);
            TrackingPrefabView view = standaloneViews.Create<TrackingPrefabView>();
            view.SetResources(resources);

            view.Load(InvalidViewAddress);
            yield return WaitFor(() => view.HasActiveInstance, "无 EntityView 组件的普通 Prefab 未完成加载");
            Assert.That(view.CurrentAddress, Is.EqualTo(InvalidViewAddress));
            Assert.That(ActiveViewCount(standaloneViews), Is.EqualTo(1));

            Assert.That(standaloneViews.Release(view), Is.True);
            Assert.That(view.HasActiveInstance, Is.False);
            Assert.That(ActiveViewCount(standaloneViews), Is.Zero);
            Assert.That(resources.TrySpawn(InvalidViewAddress, out SpawnedInstance returned), Is.True);
            resources.Recycle(returned);
        }

        [UnityTest]
        public IEnumerator ReleaseViewKeepsEntityAndAllowsRequestingSameIdAgain()
        {
            const long id = 8101;
            session.Create<SessionTestEntity>(id, Vector3.zero);
            session.RequestView(id, ViewAddress);
            yield return WaitFor(() => FindView(id) != null, "首次表现未完成绑定");

            EntityView first = FindView(id);
            Assert.That(session.ReleaseView(id), Is.True);
            Assert.That(first.IsBound, Is.False);
            Assert.That(session.TryGet(id, out _), Is.True);
            Assert.That(session.ReleaseView(id), Is.False);

            session.RequestView(id, ViewAddress);
            yield return WaitFor(() => FindView(id) != null, "同一 ID 未能再次请求表现");
            Assert.That(FindView(id).IsBound, Is.True);
            Assert.That(session.TryGet(id, out _), Is.True);
        }

        [UnityTest]
        public IEnumerator ReloadingViewDoesNotBindOldResultToNewRequest()
        {
            standaloneViews = new ViewFactory(recycling, Debug.LogException);
            EntityModelView view = standaloneViews.Create<EntityModelView>();
            view.SetResources(resources);
            const long id = 8201;
            view.Load(new EntityViewBinding(id, PendingAddress, new Vector3(1f, 0f, 0f)));
            yield return WaitFor(() => pendingProvider.HasPending, "未进入可控制的旧加载状态");

            view.Load(new EntityViewBinding(id, ViewAddress, new Vector3(2f, 0f, 0f)));
            yield return WaitFor(() => FindView(id) != null, "新地址表现未完成绑定");
            Assert.That(FindView(id).transform.position, Is.EqualTo(new Vector3(2f, 0f, 0f)));

            pendingProvider.Deliver(viewPrefab);
            yield return null;
            yield return null;

            Assert.That(FindView(id), Is.Not.Null);
            Assert.That(FindView(id).transform.position, Is.EqualTo(new Vector3(2f, 0f, 0f)));
            Assert.That(resources.TrySpawn(PendingAddress, out _), Is.False);

            Assert.That(standaloneViews.Release(view), Is.True);
            Assert.That(FindView(id), Is.Null);
        }

        /// <summary>PlayMode 用例使用的具体实体测试类型。</summary>
        public sealed class SessionTestEntity : Entity
        {
            protected override void OnEnd()
            {
            }
        }

        /// <summary>记录实例交付和归还状态的 PrefabView 测试类型。</summary>
        public sealed class TrackingPrefabView : PrefabView
        {
            public bool HasActiveInstance { get; private set; }

            protected override void OnInstanceReady(GameObject instance)
            {
                HasActiveInstance = true;
            }

            protected override void OnInstanceReleasing(GameObject instance)
            {
                HasActiveInstance = false;
            }
        }

        private GameObject CreatePrefab(AddressableAssetSettings settings, string name, string address, bool hasView)
        {
            GameObject source = new GameObject(name);
            try
            {
                if (hasView)
                {
                    source.AddComponent<EntityView>();
                }

                string path = assetFolder + "/" + name + ".prefab";
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(source, path);
                AddressableAssetEntry entry = settings.CreateOrMoveEntry(
                    AssetDatabase.AssetPathToGUID(path), settings.DefaultGroup);
                entry.address = address;
                return prefab;
            }
            finally
            {
                UObject.DestroyImmediate(source);
            }
        }

        private static EntityView FindView(long entityId)
        {
            foreach (EntityView view in UObject.FindObjectsOfType<EntityView>())
            {
                if (view.IsBound && view.EntityId == entityId)
                {
                    return view;
                }
            }

            return null;
        }

        private static object GetRequest(RequestHandle handle)
        {
            FieldInfo field = typeof(RequestHandle).GetField("request", BindingFlags.Instance | BindingFlags.NonPublic);
            return field.GetValue(handle);
        }

        private static long GetRequestVersion(object request)
        {
            PropertyInfo property = request.GetType().GetProperty(
                "Version", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return (long)property.GetValue(request);
        }

        private static int RequestPoolCount(ResourceManager manager)
        {
            object pool = GetRequestPool(manager);
            return (int)pool.GetType().GetProperty("Count").GetValue(pool);
        }

        private static void ClearRequestPool(ResourceManager manager)
        {
            object pool = GetRequestPool(manager);
            pool.GetType().GetMethod("Release").Invoke(pool, null);
        }

        private static object GetRequestPool(ResourceManager manager)
        {
            FieldInfo field = typeof(ResourceManager).GetField("requestPool", BindingFlags.Instance | BindingFlags.NonPublic);
            return field.GetValue(manager);
        }

        private static int ActiveViewCount(EntitySession session)
        {
            FieldInfo field = typeof(EntitySession).GetField("views", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return ActiveViewCount((ViewFactory)field.GetValue(session));
        }

        /// <summary>读取工厂私有活动集合，仅用于测试观察，不新增 Runtime 入口。</summary>
        private static int ActiveViewCount(ViewFactory factory)
        {
            FieldInfo field = typeof(ViewFactory).GetField("activeViews", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            var views = (IDictionary)field.GetValue(factory);
            return views.Count;
        }

        private static IEnumerator WaitFor(Func<bool> condition, string failure)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), failure);
                yield return null;
            }
        }

        /// <summary>将一个 Prefab 请求暂停，供用例显式选择底层加载完成的时机。</summary>
        private sealed class PendingPrefabProvider : ResourceProviderBase
        {
            private ProvideHandle pending;

            public PendingPrefabProvider()
            {
                // Addressables 在移除 Provider 后仍按原 ID 保留查找缓存。
                m_ProviderId = nameof(PendingPrefabProvider) + "-" + Guid.NewGuid().ToString("N");
            }

            public bool HasPending { get; private set; }

            public override void Provide(ProvideHandle provideHandle)
            {
                pending = provideHandle;
                HasPending = true;
            }

            public int ReleaseCount { get; private set; }
            public Action OnRelease { get; set; }

            public override void Release(IResourceLocation location, object obj)
            {
                ReleaseCount++;
                OnRelease?.Invoke();
            }

            public void Deliver(GameObject prefab)
            {
                ProvideHandle request = pending;
                pending = default;
                HasPending = false;
                request.Complete(prefab, true, null);
            }
        }

        /// <summary>暂停一个 TextAsset 请求，供用例显式选择成功、失败或空结果的完成时机。</summary>
        private sealed class PendingTextAssetProvider : ResourceProviderBase
        {
            private ProvideHandle pending;

            public PendingTextAssetProvider()
            {
                // Addressables 在移除 Provider 后仍按原 ID 保留查找缓存。
                m_ProviderId = nameof(PendingTextAssetProvider) + "-" + Guid.NewGuid().ToString("N");
            }

            public bool HasPending { get; private set; }

            public int ProvideCount { get; private set; }
            public int ReleaseCount { get; private set; }
            public Action OnNextProvide { get; set; }

            public override void Provide(ProvideHandle provideHandle)
            {
                ProvideCount++;
                pending = provideHandle;
                HasPending = true;
                Action onProvide = OnNextProvide;
                OnNextProvide = null;
                onProvide?.Invoke();
            }

            public override void Release(IResourceLocation location, object obj)
            {
                ReleaseCount++;
            }

            public void Complete(TextAsset asset)
            {
                ProvideHandle request = pending;
                pending = default;
                HasPending = false;
                request.Complete(asset, true, null);
            }

            public void Fail(Exception exception)
            {
                ProvideHandle request = pending;
                pending = default;
                HasPending = false;
                request.Complete<TextAsset>(null, false, exception);
            }
        }
    }
}
#endif
