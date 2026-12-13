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
    public sealed partial class EntitySessionTests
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
            viewPrefab = CreatePrefab(settings, "ViewComponent", ViewAddress, true);
            CreatePrefab(settings, "NoViewComponent", InvalidViewAddress, false);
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
            ExceptionService.Init();
            recycling = RecycleFactory.Init();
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
            ExceptionService.Instance.Release();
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
            ViewComponent boundComponent = FindView(id);
            Assert.That(boundComponent.transform.position, Is.EqualTo(position));

            Assert.That(session.TryRelease(id), Is.True);
            Assert.That(session.TryGet(id, out _), Is.False);
            Assert.That(session.TryGetView(id, out _), Is.False);
            Assert.That(boundComponent.IsBound, Is.False);
            Assert.That(boundComponent.gameObject.activeSelf, Is.False);
            Assert.That(resources.TrySpawn(ViewAddress, out SpawnedInstance borrowed), Is.True);
            try
            {
                Assert.That(borrowed.GameObject, Is.SameAs(boundComponent.gameObject));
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

            Assert.That(session.TryRelease(oldId), Is.True);
            recycling.ProcessPendingRecycles();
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
            LogAssert.Expect(LogType.Exception, new Regex("The spawned prefab has no ViewComponent"));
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
            ViewComponent boundComponent = FindView(boundId);

            session.Close();
            pendingProvider.Deliver(viewPrefab);
            yield return null;
            yield return null;

            Assert.That(session.TryGet(boundId, out _), Is.False);
            Assert.That(session.TryGet(pendingId, out _), Is.False);
            Assert.That(boundComponent.IsBound, Is.False);
            Assert.That(boundComponent.gameObject.activeSelf, Is.False);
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
            pendingProvider.DiscardPending();
            yield return null;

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

            Assert.That(session.TryRelease(pendingId), Is.True);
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
            ViewComponent boundComponent = FindView(boundId);

            Assert.That(session.TryRelease(boundId), Is.True);
            Assert.That(ActiveViewCount(session), Is.Zero);
            Assert.That(boundComponent.IsBound, Is.False);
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
            standaloneViews = new ViewFactory(recycling);
            PrefabView view = standaloneViews.Create<PrefabView>();
            view.SetResources(resources);

            view.LoadBound(ViewAddress, new Vector3(1f, 0f, 0f));
            yield return WaitFor(() => GetViewComponent(view) != null, "首次模型未完成绑定");

            view.LoadBound(ViewAddress, new Vector3(2f, 0f, 0f));
            yield return WaitFor(
                () => GetViewComponent(view) != null &&
                      GetViewComponent(view).transform.position == new Vector3(2f, 0f, 0f),
                "重载后旧实例未解绑或新绑定未完成");

            Assert.That(GetViewComponent(view).IsBound, Is.True);
            Assert.That(standaloneViews.Release(view), Is.True);
            Assert.That(GetViewComponent(view), Is.Null);
        }

        [UnityTest]
        public IEnumerator StandalonePrefabViewLoadsWithoutEntityOrViewComponent()
        {
            standaloneViews = new ViewFactory(recycling);
            PrefabView view = standaloneViews.Create<PrefabView>();
            view.SetResources(resources);

            GameObject readyInstance = null;
            view.Load(InvalidViewAddress, (_, instance) => readyInstance = instance);
            yield return WaitFor(() => readyInstance != null, "无 ViewComponent 组件的普通 Prefab 未完成加载");
            Assert.That(view.CurrentAddress, Is.EqualTo(InvalidViewAddress));
            Assert.That(view.IsBound, Is.False);
            Assert.That(readyInstance.GetComponent<ViewComponent>(), Is.Null);
            Assert.That(ActiveViewCount(standaloneViews), Is.EqualTo(1));

            Assert.That(standaloneViews.Release(view), Is.True);
            Assert.That(readyInstance.activeSelf, Is.False);
            Assert.That(ActiveViewCount(standaloneViews), Is.Zero);
            Assert.That(resources.TrySpawn(InvalidViewAddress, out SpawnedInstance returned), Is.True);
            try
            {
                Assert.That(returned.GameObject, Is.SameAs(readyInstance));
            }
            finally
            {
                resources.Recycle(returned);
            }
        }

        [UnityTest]
        public IEnumerator StandalonePrefabViewCanReleaseFromItsReadyCallback()
        {
            standaloneViews = new ViewFactory(recycling);
            PrefabView view = standaloneViews.Create<PrefabView>();
            view.SetResources(resources);
            bool released = false;
            PrefabView replacement = null;
            object endedUsage = null;
            object replacementUsage = null;

            view.Load(InvalidViewAddress, (readyView, _) =>
            {
                endedUsage = GetCurrentUsage(readyView);
                released = standaloneViews.Release(readyView);
                recycling.ProcessPendingRecycles();
                replacement = standaloneViews.Create<PrefabView>();
                replacement.SetResources(resources);
                replacement.LoadBound(PendingAddress, Vector3.zero);
                replacementUsage = GetCurrentUsage(replacement);
            });
            yield return WaitFor(() => replacementUsage != null, "就绪回调中未完成归还和下一次加载");

            Assert.That(released, Is.True);
            Assert.That(replacementUsage, Is.Not.SameAs(endedUsage));
            Assert.That(standaloneViews.Release(replacement), Is.True);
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

            ViewComponent first = FindView(id);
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
        public IEnumerator ReusedPrefabUsageIgnoresTheCancelledLoad()
        {
            standaloneViews = new ViewFactory(recycling);
            PrefabView view = standaloneViews.Create<PrefabView>();
            view.SetResources(resources);
            int oldNotifications = 0;
            view.LoadBound(PendingAddress, new Vector3(1f, 0f, 0f), (_, __) => oldNotifications++, _ => oldNotifications++);
            yield return WaitFor(() => pendingProvider.HasPending, "未进入可控制的旧加载状态");
            object firstUsage = GetCurrentUsage(view);

            view.LoadBound(ViewAddress, new Vector3(2f, 0f, 0f));
            Assert.That(GetCurrentUsage(view), Is.Not.SameAs(firstUsage));
            recycling.ProcessPendingRecycles();

            var replacementPosition = new Vector3(3f, 0f, 0f);
            int readyNotifications = 0;
            view.LoadBound(ReuseAddress, replacementPosition, (_, __) => readyNotifications++);
            Assert.That(GetCurrentUsage(view), Is.SameAs(firstUsage));
            yield return WaitFor(() => reuseProvider.HasPending, "复借的凭证未进入可控制的新加载状态");

            pendingProvider.Deliver(viewPrefab);
            yield return null;
            yield return null;

            Assert.That(oldNotifications, Is.Zero);
            Assert.That(readyNotifications, Is.Zero);
            Assert.That(view.IsBound, Is.False);
            Assert.That(view.CurrentAddress, Is.EqualTo(ReuseAddress));
            Assert.That(resources.TrySpawn(PendingAddress, out _), Is.False);

            reuseProvider.Deliver(viewPrefab);
            yield return WaitFor(() => view.IsBound, "复借的凭证未完成新请求绑定");
            Assert.That(readyNotifications, Is.EqualTo(1));
            Assert.That(GetViewComponent(view).transform.position, Is.EqualTo(replacementPosition));

            Assert.That(standaloneViews.Release(view), Is.True);
            Assert.That(GetViewComponent(view), Is.Null);
        }

        [UnityTest]
        public IEnumerator InitialViewIsUnavailableUntilBound()
        {
            const long id = 8400;
            session.Create<SessionTestEntity>(id, Vector3.zero);
            session.RequestView(id, PendingAddress);
            yield return WaitFor(() => pendingProvider.HasPending, "初始表现未进入可控加载");

            Assert.That(session.TryGetView(id, out PrefabView view), Is.False);
            Assert.That(view, Is.Null);
            Assert.Throws<InvalidOperationException>(() => session.ReplaceView(id, ViewAddress));

            pendingProvider.Deliver(viewPrefab);
            yield return WaitFor(() => session.TryGetView(id, out _), "绑定后的表现未能查询");
            Assert.DoesNotThrow(() => session.ReplaceView(id, ViewAddress));
        }

        [UnityTest]
        public IEnumerator ReplaceKeepsOldViewUntilNewViewBinds()
        {
            const long id = 8401;
            session.Create<SessionTestEntity>(id, Vector3.zero);
            session.RequestView(id, ViewAddress);
            yield return WaitFor(() => FindView(id) != null, "初始 View 未完成绑定");
            ViewComponent oldView = FindView(id);

            session.ReplaceView(id, PendingAddress);
            yield return WaitFor(() => pendingProvider.HasPending, "替换请求未进入可控加载");
            Assert.That(FindView(id), Is.SameAs(oldView));
            Assert.That(oldView.IsBound, Is.True);

            pendingProvider.Deliver(viewPrefab);
            yield return WaitFor(() => FindView(id) != null && !oldView.IsBound, "替换后的 View 未完成绑定");
            Assert.That(FindView(id), Is.Not.SameAs(oldView));
            Assert.That(FindView(id).IsBound, Is.True);
            Assert.That(session.TryGet(id, out _), Is.True);
        }

        [UnityTest]
        public IEnumerator ReplaceFailureKeepsOldView()
        {
            const long id = 8402;
            session.Create<SessionTestEntity>(id, Vector3.zero);
            session.RequestView(id, ViewAddress);
            yield return WaitFor(() => FindView(id) != null, "初始 View 未完成绑定");
            ViewComponent oldView = FindView(id);

            LogAssert.Expect(LogType.Exception, new Regex("The spawned prefab has no ViewComponent"));
            session.ReplaceView(id, InvalidViewAddress);
            SpawnedInstance returned = default;
            yield return WaitFor(
                () => resources.TrySpawn(InvalidViewAddress, out returned), "失败替换的实例未被归还");
            resources.Recycle(returned);

            Assert.That(FindView(id), Is.SameAs(oldView));
            Assert.That(oldView.IsBound, Is.True);
        }

        [UnityTest]
        public IEnumerator RetireDuringReplaceReleasesBothViews()
        {
            const long id = 8403;
            session.Create<SessionTestEntity>(id, Vector3.zero);
            session.RequestView(id, ViewAddress);
            yield return WaitFor(() => FindView(id) != null, "初始 View 未完成绑定");

            session.ReplaceView(id, PendingAddress);
            yield return WaitFor(() => pendingProvider.HasPending, "替换请求未进入可控加载");

            Assert.That(session.TryRelease(id), Is.True);
            Assert.That(ActiveViewCount(session), Is.Zero);

            pendingProvider.Deliver(viewPrefab);
            yield return null;
            yield return null;

            Assert.That(session.TryGet(id, out _), Is.False);
            Assert.That(FindView(id), Is.Null);
            Assert.That(resources.TrySpawn(PendingAddress, out _), Is.False);
        }

        /// <summary>PlayMode 用例使用的具体实体测试类型。</summary>
        public sealed class SessionTestEntity : Entity
        {
            protected override void OnRelease()
            {
            }
        }

        private GameObject CreatePrefab(AddressableAssetSettings settings, string name, string address, bool hasView)
        {
            GameObject source = new GameObject(name);
            try
            {
                if (hasView)
                {
                    source.AddComponent<ViewComponent>();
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

        private ViewComponent FindView(long entityId)
        {
            if (!session.TryGetView(entityId, out PrefabView view))
            {
                return null;
            }

            return GetViewComponent(view);
        }

        private static ViewComponent GetViewComponent(PrefabView view)
        {
            object usage = GetCurrentUsage(view);
            if (usage == null)
            {
                return null;
            }

            FieldInfo componentField = usage.GetType().GetField("boundComponent", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(componentField, Is.Not.Null);
            return (ViewComponent)componentField.GetValue(usage);
        }

        private static object GetCurrentUsage(PrefabView view)
        {
            FieldInfo usageField = typeof(PrefabView).GetField("currentUsage", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(usageField, Is.Not.Null);
            return usageField.GetValue(view);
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

            public void Deliver(GameObject prefab)
            {
                ProvideHandle request = pending;
                pending = default;
                HasPending = false;
                request.Complete(prefab, true, null);
            }

            /// <summary>服务释放后丢弃未完成的 ProvideHandle，不再触发旧回调。</summary>
            public void DiscardPending()
            {
                pending = default;
                HasPending = false;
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

            public override void Provide(ProvideHandle provideHandle)
            {
                pending = provideHandle;
                HasPending = true;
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
