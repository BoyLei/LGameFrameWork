using System;
using System.Collections.Generic;
using AddressableResources;
using LGame.Game.Views;
using LGameFramework.Core;
using NUnit.Framework;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace LGame.Game.Tests
{
    /// <summary>用受控借用与时钟验证一次播放的身份、迟到及媒体所有权。</summary>
    public sealed class FxPlayerPlaybackTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();
        private RecycleFactory recycling;
        private FxPlayer player;
        private Loader loader;
        private double now;

        [SetUp]
        public void SetUp()
        {
            recycling = RecycleFactory.Init();
            loader = new Loader();
            now = 0d;
            player = new FxPlayer(new ResourceManager(), recycling, loader, () => now);
        }

        [TearDown]
        public void TearDown()
        {
            player.Close();
            recycling.Release();
            foreach (GameObject root in objects)
            {
                if (root != null)
                {
                    UObject.DestroyImmediate(root);
                }
            }

            objects.Clear();
        }

        [Test]
        public void SameAddressKeepsIndependentHandlesAndStopsOneBorrow()
        {
            FxHandle first = player.Play(Request(new Binding(), duration: 1f));
            FxHandle second = player.Play(Request(new Binding(), duration: 1f));
            Assert.That(first.IsValid && second.IsValid, Is.True);
            Assert.That(first.Id, Is.Not.EqualTo(second.Id));
            GameObject firstRoot = MakeRoot();
            GameObject secondRoot = MakeRoot();
            loader.Borrows[0].Deliver(firstRoot);
            loader.Borrows[1].Deliver(secondRoot);
            Assert.That(player.Stop(first), Is.True);
            Assert.That(player.Stop(first), Is.False);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
            Assert.That(secondRoot.activeSelf, Is.True);
            Assert.That(loader.Borrows[1].ReturnCount, Is.Zero);
            now = 1.0d;
            player.Tick(0f);
            Assert.That(loader.Borrows[1].ReturnCount, Is.EqualTo(1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OverdueOrStoppedDeliveryNeverAttachesAndReturnsOnce(bool explicitlyStopped)
        {
            var binding = new Binding();
            FxHandle handle = player.Play(Request(binding, duration: 1f));
            if (explicitlyStopped)
            {
                Assert.That(player.Stop(handle), Is.True);
                Assert.That(loader.Borrows[0].CancelCount, Is.EqualTo(1));
            }
            else
            {
                // 不先 Tick：晚交付必须直接读当前时钟，不读上一帧缓存。
                now = 1.0d;
            }

            GameObject root = MakeRoot();
            var probe = root.AddComponent<FxPlayerActivationProbe>();
            loader.Borrows[0].Deliver(root);
            player.Tick(0f);
            Assert.That(root.activeSelf, Is.False);
            Assert.That(probe.EnableCount, Is.Zero);
            Assert.That(binding.AttachCount, Is.Zero);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
            Assert.That(player.Stop(handle), Is.False);
        }

        [Test]
        public void ExpiryBeforeLoadAndMissingAimSkipButUnreadyPoseMayWait()
        {
            var binding = new Binding { Pose = FxPoseState.MissingAimTarget };
            Assert.That(player.Play(Request(binding, duration: 5f)).IsValid, Is.False);
            binding.Pose = FxPoseState.NotReady;
            Assert.That(player.Play(Request(binding, duration: 1f, trigger: -1d)).IsValid, Is.False);
            Assert.That(loader.Borrows, Is.Empty);

            now = 0d;
            Assert.That(player.Play(Request(binding, duration: 1f)).IsValid, Is.True);
            GameObject root = MakeRoot();
            loader.Borrows[0].Deliver(root);
            Assert.That(root.activeSelf, Is.False);

            now = 0.5d;
            binding.Pose = FxPoseState.Ready;
            binding.Notify();
            Assert.That(root.activeSelf, Is.True);
            now = 1d;
            player.Tick(0f);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
            Assert.That(binding.DetachCount, Is.EqualTo(1));
        }

        [Test]
        public void AudienceIsCheckedOnceBeforeBorrowButSourceRemainsLive()
        {
            var denied = new Binding { Audience = false };
            Assert.That(player.Play(Request(denied, duration: 1f)).IsValid, Is.False);
            Assert.That(denied.AudienceChecks, Is.EqualTo(1));
            Assert.That(loader.Borrows, Is.Empty);
            Assert.That(denied.AttachCount, Is.Zero);

            var accepted = new Binding { Source = false };
            FxHandle handle = player.Play(Request(accepted, duration: 1f));
            Assert.That(handle.IsValid, Is.True);
            accepted.Audience = false;
            GameObject root = MakeRoot();
            MeshRenderer renderer = root.AddComponent<MeshRenderer>();
            loader.Borrows[0].Deliver(root);
            Assert.That(root.activeSelf, Is.False);
            Assert.That(renderer.enabled, Is.False);

            accepted.Source = true;
            accepted.Notify();
            Assert.That(root.activeSelf, Is.True);
            Assert.That(renderer.enabled, Is.True);
            Assert.That(accepted.AudienceChecks, Is.EqualTo(1));
            Assert.That(player.Play(Request(accepted, duration: 1f)).IsValid, Is.False,
                "只有随后发起的新 Play 使用现在的观众");
            Assert.That(loader.Borrows.Count, Is.EqualTo(1));
            Assert.That(renderer.enabled, Is.True);
            accepted.Source = false;
            accepted.Notify();
            Assert.That(root.activeSelf, Is.True);
            Assert.That(renderer.enabled, Is.False);
            now = 1d;
            player.Tick(0f);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
            Assert.That(renderer.enabled, Is.True, "归还恢复原 Renderer 状态");
        }

        [TestCase("source")]
        [TestCase("aoi")]
        public void FirstDeliveryRequiresAllGatesBeforeOnEnable(string denied)
        {
            var binding = new Binding();
            var settings = new FxPlaybackSettings(1f, restartWhenSeekUnsupported: true);
            player.Play(new FxRequest("fx/test", 0d, settings, binding));
            GameObject root = MakeRoot();
            var probe = root.AddComponent<FxPlayerActivationProbe>();
            binding.Aoi = denied != "aoi";
            binding.Source = denied != "source";
            loader.Borrows[0].Deliver(root);
            Assert.That(probe.EnableCount, Is.Zero);
            Assert.That(root.activeSelf, Is.False);

            now = 0.7d;
            binding.Aoi = true;
            binding.Source = true;
            binding.Notify();
            Assert.That(probe.EnableCount, Is.EqualTo(1));
            Assert.That(root.activeSelf, Is.True);

            now = 1d;
            player.Tick(0f);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
        }

        [Test]
        public void HidingSourceInsideOnEnableCannotUnhideTheRenderer()
        {
            var binding = new Binding();
            player.Play(Request(binding, duration: 1f));
            GameObject root = MakeRoot();
            MeshRenderer renderer = root.AddComponent<MeshRenderer>();
            var probe = root.AddComponent<FxPlayerActivationProbe>();
            probe.Enabled = () =>
            {
                Assert.That(renderer.enabled, Is.False);
                binding.Source = false;
                binding.Notify();
            };
            loader.Borrows[0].Deliver(root);
            Assert.That(probe.EnableCount, Is.EqualTo(1));
            Assert.That(renderer.enabled, Is.False);
        }

        [Test]
        public void ClipInSpeedAndEmissionDelayDoNotExtendConfiguredDuration()
        {
            var settings = new FxPlaybackSettings(2f, 0.5f, 1f, 2f);
            Assert.That(settings.SampleAt(0.5d), Is.EqualTo(2d));
            var binding = new Binding();
            player.Play(new FxRequest("fx/test", 0d, settings, binding));
            GameObject root = MakeRoot();
            ParticleSystem particles = root.AddComponent<ParticleSystem>();
            loader.Borrows[0].Deliver(root);
            Assert.That(particles.isPlaying, Is.False);
            now = 1d;
            player.Tick(0f);
            Assert.That(particles.isPlaying, Is.True);
            now = 2d;
            player.Tick(0f);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
        }

        [TestCase(0f, false)]
        [TestCase(0.5f, false)]
        [TestCase(0f, true)]
        [TestCase(0.5f, true)]
        public void AuthoredSpeedScalesProgressButNotClipIn(float clipIn, bool resumeFromAoi)
        {
            const float delay = 0.25f;
            const float speed = 2f;
            const double resumedAt = delay + 0.5d;
            var settings = new FxPlaybackSettings(3f, delay, clipIn, speed);
            var resumedBinding = new Binding();
            player.Play(new FxRequest("fx/test", 0d, settings, new Binding()));
            player.Play(new FxRequest("fx/test", 0d, settings, resumedBinding));

            ParticleSystem[] continuous = MakeParticleClockPair(out GameObject continuousRoot);
            ParticleSystem[] resumed = MakeParticleClockPair(out GameObject resumedRoot);
            loader.Borrows[0].Deliver(continuousRoot);
            if (resumeFromAoi)
            {
                loader.Borrows[1].Deliver(resumedRoot);
            }

            Assert.That(continuous[0].isPlaying, Is.False, "发射前还未启动粒子");
            now = delay;
            player.Tick(0f);
            Assert.That(continuous[0].time, Is.EqualTo(clipIn).Within(0.03f));
            Assert.That(continuous[1].time, Is.EqualTo(clipIn).Within(0.03f));
            if (resumeFromAoi)
            {
                resumedBinding.Aoi = false;
                resumedBinding.Notify();
                Assert.That(resumed[0].isPaused, Is.True);
            }

            // 用 Unity 原生粒子继续从初始 ClipIn 向前走，不重播、不走被测的补播路径。
            // EditMode 没有运行态逐帧推进；用 1× 和已经换算的模拟时间作确定性对照。
            AdvanceParticleClock(continuous[0], 0.5f);
            AdvanceParticleClock(continuous[1], 2f);
            now = resumedAt;
            if (resumeFromAoi)
            {
                resumedBinding.Aoi = true;
                resumedBinding.Notify();
            }
            else
            {
                loader.Borrows[1].Deliver(resumedRoot);
            }

            AssertParticleClockAndBurst(continuous[0], resumed[0], clipIn + 0.5f, 1f);
            AssertParticleClockAndBurst(continuous[1], resumed[1], clipIn + 2f, 4f);
            now = 3d;
            player.Tick(0f);
            Assert.That(loader.Borrows[1].ReturnCount, Is.EqualTo(1), "素材速率不延长约定有效期");
            Assert.That(resumed[0].main.simulationSpeed, Is.EqualTo(0.5f));
            Assert.That(resumed[1].main.simulationSpeed, Is.EqualTo(2f));
        }

        private ParticleSystem[] MakeParticleClockPair(out GameObject root)
        {
            root = MakeRoot();
            var slow = new GameObject("slow particle");
            var fast = new GameObject("fast particle");
            slow.transform.SetParent(root.transform, false);
            fast.transform.SetParent(root.transform, false);
            return new[] { AddClockEmitter(slow, 0.5f), AddClockEmitter(fast, 2f) };
        }

        private static ParticleSystem AddClockEmitter(GameObject target, float authoredSpeed)
        {
            ParticleSystem system = target.AddComponent<ParticleSystem>();
            system.useAutoRandomSeed = false;
            system.randomSeed = 123;
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.simulationSpeed = authoredSpeed;
            main.startLifetime = 8f;
            main.startSpeed = 0f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0.2f, (short)1) });
            return system;
        }

        private static void AdvanceParticleClock(ParticleSystem system, float particleSeconds)
        {
            ParticleSystem.MainModule main = system.main;
            float speed = main.simulationSpeed;
            main.simulationSpeed = 1f;
            system.Simulate(particleSeconds, false, false, true);
            main.simulationSpeed = speed;
        }

        private static void AssertParticleClockAndBurst(ParticleSystem continuous, ParticleSystem resumed,
            float expectedTime, float runtimeSpeed)
        {
            Assert.That(continuous.time, Is.EqualTo(expectedTime).Within(0.03f));
            Assert.That(resumed.time, Is.EqualTo(continuous.time).Within(0.03f));
            Assert.That(resumed.main.simulationSpeed, Is.EqualTo(runtimeSpeed));
            var reference = new ParticleSystem.Particle[2];
            var recovered = new ParticleSystem.Particle[2];
            Assert.That(continuous.GetParticles(reference), Is.EqualTo(1));
            Assert.That(resumed.GetParticles(recovered), Is.EqualTo(1));
            Assert.That(recovered[0].remainingLifetime, Is.EqualTo(reference[0].remainingLifetime).Within(0.05f));
        }

        [Test]
        public void UnboundedLoopPausesOutsideAoiAndNaturalStopKeepsOnlyExistingParticles()
        {
            var binding = new Binding();
            var settings = new FxPlaybackSettings(0f, loop: true);
            FxHandle handle = player.Play(new FxRequest("fx/test", 0d, settings, binding));
            GameObject root = MakeRoot();
            ParticleSystem particles = root.AddComponent<ParticleSystem>();
            loader.Borrows[0].Deliver(root);
            now = 10d;
            player.Tick(0f);
            Assert.That(loader.Borrows[0].ReturnCount, Is.Zero);

            binding.Aoi = false;
            binding.Notify();
            Assert.That(particles.isPaused, Is.True);
            now = 11d;
            binding.Aoi = true;
            binding.Notify();
            Assert.That(particles.isPlaying, Is.True);
            particles.Emit(1);
            Assert.That(player.Stop(handle, FxStopMode.Natural), Is.True);
            Assert.That(loader.Borrows[0].ReturnCount, Is.Zero);
            Assert.That(particles.particleCount, Is.GreaterThan(0));

            binding.Aoi = false;
            binding.Notify();
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
            Assert.That(player.Stop(handle), Is.False);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SessionAoiPolicyKeepsOriginalLifetimeAndNeverActivatesOutsideAoi(bool pause)
        {
            player.Close();
            player = new FxPlayer(new ResourceManager(), recycling, loader, () => now,
                pauseParticlesOutsideAoi: pause);
            var binding = new Binding();
            FxHandle handle = player.Play(new FxRequest("fx/test", 0d,
                new FxPlaybackSettings(2f, loop: true), binding));
            GameObject root = MakeRoot();
            ParticleSystem particles = root.AddComponent<ParticleSystem>();
            var renderer = root.GetComponent<ParticleSystemRenderer>();
            loader.Borrows[0].Deliver(root);

            binding.Aoi = false;
            binding.Notify();
            Assert.That(renderer.enabled, Is.False);
            Assert.That(particles.isPaused, Is.EqualTo(pause));
            Assert.That(loader.Borrows[0].ReturnCount, Is.Zero);

            var delayed = new Binding { Aoi = false };
            player.Play(new FxRequest("fx/test", 0d, new FxPlaybackSettings(2f), delayed));
            GameObject unseen = MakeRoot();
            unseen.AddComponent<ParticleSystem>();
            loader.Borrows[1].Deliver(unseen);
            Assert.That(unseen.activeSelf, Is.False);

            now = 2d;
            player.Tick(0f);
            binding.Aoi = true;
            binding.Notify();
            delayed.Aoi = true;
            delayed.Notify();
            Assert.That(unseen.activeSelf, Is.False);
            Assert.That(root.activeSelf, Is.False);
            Assert.That(player.Stop(handle), Is.False);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
            Assert.That(loader.Borrows[1].ReturnCount, Is.EqualTo(1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SessionAoiRenderOnlyNaturalTailWorksBeforeOrAfterExit(bool stopBeforeExit)
        {
            player.Close();
            player = new FxPlayer(new ResourceManager(), recycling, loader, () => now,
                pauseParticlesOutsideAoi: false);
            var binding = new Binding();
            FxHandle handle = player.Play(new FxRequest("fx/test", 0d,
                new FxPlaybackSettings(0f, loop: true), binding));
            GameObject root = MakeRoot();
            var particles = root.AddComponent<ParticleSystem>();
            loader.Borrows[0].Deliver(root);
            particles.Emit(1);

            if (stopBeforeExit)
            {
                Assert.That(player.Stop(handle, FxStopMode.Natural), Is.True);
            }
            binding.Aoi = false;
            binding.Notify();
            if (!stopBeforeExit)
            {
                Assert.That(player.Stop(handle, FxStopMode.Natural), Is.True);
            }

            Assert.That(particles.isPaused, Is.False);
            Assert.That(root.GetComponent<ParticleSystemRenderer>().enabled, Is.False);
            Assert.That(particles.particleCount, Is.GreaterThan(0));
            Assert.That(loader.Borrows[0].ReturnCount, Is.Zero);
            particles.Clear(false);
            player.Tick(0f);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
            Assert.That(player.Stop(handle), Is.False);
        }

        [Test]
        public void SessionAoiRenderOnlyDetectsNaturalCompletionOutsideAoi()
        {
            player.Close();
            player = new FxPlayer(new ResourceManager(), recycling, loader, () => now,
                pauseParticlesOutsideAoi: false);
            var binding = new Binding();
            player.Play(new FxRequest("fx/test", 0d, new FxPlaybackSettings(0f), binding));
            GameObject root = MakeRoot();
            var particles = root.AddComponent<ParticleSystem>();
            loader.Borrows[0].Deliver(root);
            binding.Aoi = false;
            binding.Notify();
            particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            player.Tick(0f);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
        }

        [TestCase(false, 0f)]
        [TestCase(true, 0f)]
        [TestCase(false, 0.25f)]
        [TestCase(true, 0.25f)]
        public void UnsupportedSeekOnlyStartsFromBeginningWithTheExplicitOptIn(bool allowRestart, float clipIn)
        {
            var binding = new Binding();
            var settings = new FxPlaybackSettings(1f, clipInSeconds: clipIn, restartWhenSeekUnsupported: allowRestart);
            player.Play(new FxRequest("fx/test", 0d, settings, binding));
            GameObject root = MakeRoot();
            root.AddComponent<Animator>();
            var particle = root.AddComponent<ParticleSystem>();
            var probe = root.AddComponent<FxPlayerActivationProbe>();
            now = clipIn == 0f ? 0.5d : 0d;
            loader.Borrows[0].Deliver(root);
            Assert.That(probe.EnableCount, Is.EqualTo(allowRestart ? 1 : 0));
            Assert.That(root.activeSelf, Is.EqualTo(allowRestart));
            Assert.That(particle.time, Is.EqualTo(0f).Within(0.03f), "降级不会应用 Clip In 或恢复进度");
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(allowRestart ? 0 : 1));
            now = 1d;
            player.Tick(0f);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FrameAfterEmissionThresholdIsOnlyLateIfNotAlreadyReady(bool deliveredLate)
        {
            var binding = new Binding();
            var settings = new FxPlaybackSettings(1f, emissionDelaySeconds: 0.2f);
            player.Play(new FxRequest("fx/test", 0d, settings, binding));
            GameObject root = MakeRoot();
            var probe = root.AddComponent<FxPlayerActivationProbe>();
            ParticleSystem particles = root.AddComponent<ParticleSystem>();
            if (deliveredLate)
            {
                now = 0.216d;
                loader.Borrows[0].Deliver(root);
                Assert.That(probe.EnableCount, Is.Zero, "真正晚交付的不可 seek 才跳过");
                Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
                return;
            }

            loader.Borrows[0].Deliver(root);
            Assert.That(probe.EnableCount, Is.EqualTo(1));
            Assert.That(particles.isPlaying, Is.False);
            now = 0.216d;
            player.Tick(0f);
            Assert.That(particles.isPlaying, Is.True, "已就绪后跨发射阈值的首帧不是补播");
            Assert.That(loader.Borrows[0].ReturnCount, Is.Zero);
            now = 1d;
            player.Tick(0f);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1), "首帧量化没有延长截止时间");
        }

        [Test]
        public void EndObserverRunsOnceAfterCleanupAndCannotReviveStoppedHandle()
        {
            var binding = new Binding();
            FxHandle handle = player.Play(Request(binding, duration: 1f));
            loader.Borrows[0].Deliver(MakeRoot());
            int notices = 0;
            Assert.That(player.TryObserveEnd(handle, ended =>
            {
                notices++;
                Assert.That(ended.Id, Is.EqualTo(handle.Id));
                Assert.That(binding.DetachCount, Is.EqualTo(1));
                Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
                Assert.That(player.Stop(ended), Is.False);
                Assert.That(player.TryObserveEnd(ended, _ => { }), Is.False);
            }), Is.True);
            Assert.That(player.TryObserveEnd(handle, _ => { }), Is.False, "唯一宿主只登记一个观察者");

            now = 1d;
            player.Tick(0f);
            player.Close();
            Assert.That(notices, Is.EqualTo(1));
        }

        [Test]
        public void SynchronousDeliveryDoesNotKeepCancellationAndCloseReturnsTheLease()
        {
            var binding = new Binding();
            loader.SynchronousRoot = MakeRoot();
            FxHandle handle = player.Play(Request(binding, duration: 1f));
            Assert.That(handle.IsValid, Is.True);
            Assert.That(binding.AttachCount, Is.EqualTo(1));
            player.Close();
            player.Close();
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
            Assert.That(loader.Borrows[0].CancelCount, Is.Zero);
            Assert.That(binding.DetachCount, Is.EqualTo(1));
        }

        [Test]
        public void StagedFxMigratesTheSameInactiveInstanceBeforeAoiAndAudiencePermitRendering()
        {
            Transform staging = UseStagingRoot();
            Transform slot = MakeRoot().transform;
            slot.gameObject.SetActive(true);
            var binding = new Binding { Pose = FxPoseState.WaitingForModel, Aoi = false, ReadyParent = slot };
            var settings = new FxPlaybackSettings(2f, restartWhenSeekUnsupported: true);
            FxHandle handle = player.Play(new FxRequest("fx/test", 0d, settings, binding));

            GameObject root = MakeRoot();
            root.transform.localPosition = new Vector3(1f, 2f, 3f);
            var authoredPosition = root.transform.localPosition;
            MeshRenderer renderer = root.AddComponent<MeshRenderer>();
            var probe = root.AddComponent<FxPlayerActivationProbe>();
            loader.Borrows[0].Deliver(root);
            Transform anchor = root.transform.parent;
            Assert.That(anchor.parent, Is.SameAs(staging));
            Assert.That(root.activeSelf, Is.False);
            Assert.That(renderer.enabled, Is.False);
            Assert.That(probe.EnableCount, Is.Zero);

            now = 0.5d;
            binding.Source = false;
            binding.Pose = FxPoseState.Ready;
            binding.Notify();
            Assert.That(anchor.parent, Is.SameAs(slot), "AOI 外也先完成迁挂");
            Assert.That(root.transform.parent, Is.SameAs(anchor));
            Assert.That(root.transform.localPosition, Is.EqualTo(authoredPosition));
            Assert.That(root.activeSelf, Is.False);
            binding.Aoi = true;
            binding.Notify();
            Assert.That(probe.EnableCount, Is.Zero, "迁挂和 AOI 不能覆盖来源显隐");
            probe.Enabled = () =>
            {
                Assert.That(anchor.parent, Is.SameAs(slot));
                Assert.That(renderer.enabled, Is.False, "首次 OnEnable 内渲染仍隐藏");
            };
            binding.Source = true;
            binding.Notify();
            Assert.That(renderer.enabled, Is.True);
            Assert.That(probe.EnableCount, Is.EqualTo(1));
            Assert.That(loader.Borrows, Has.Count.EqualTo(1));
            Assert.That(player.Stop(handle), Is.True);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
        }

        [Test]
        public void StagedPureParticleResumesAtTheOriginalClock()
        {
            Transform staging = UseStagingRoot();
            var binding = new Binding { Pose = FxPoseState.WaitingForModel };
            var settings = new FxPlaybackSettings(1f, emissionDelaySeconds: 0.125f, clipInSeconds: 0.25f, speed: 2f);
            player.Play(new FxRequest("fx/test", 0d, settings, binding));
            GameObject root = MakeRoot();
            ParticleSystem particle = root.AddComponent<ParticleSystem>();
            loader.Borrows[0].Deliver(root);
            Transform anchor = root.transform.parent;
            Assert.That(anchor.parent, Is.SameAs(staging));

            now = 0.625d;
            player.Tick(0f);
            Assert.That(root.activeSelf, Is.False);
            Assert.That(particle.time, Is.Zero);
            binding.Pose = FxPoseState.Ready;
            binding.Notify();
            Assert.That(anchor.parent, Is.Null);
            Assert.That(particle.time, Is.EqualTo(1.25f).Within(0.03f));
            now = 1d;
            player.Tick(0f);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
        }

        [TestCase("stop-before-delivery")]
        [TestCase("stop")]
        [TestCase("expired")]
        [TestCase("failed")]
        public void StagedOrPendingFxCannotMigrateAfterTerminalDecision(string reason)
        {
            Transform staging = UseStagingRoot();
            var binding = new Binding { Pose = FxPoseState.WaitingForModel };
            FxHandle handle = player.Play(Request(binding, duration: reason == "failed" ? 0f : 1f));
            bool stopBeforeDelivery = reason == "stop-before-delivery";
            if (stopBeforeDelivery)
            {
                Assert.That(player.Stop(handle), Is.True);
                Assert.That(loader.Borrows[0].CancelCount, Is.EqualTo(1));
            }

            GameObject root = MakeRoot();
            var probe = root.AddComponent<FxPlayerActivationProbe>();
            loader.Borrows[0].Deliver(root);
            if (!stopBeforeDelivery)
            {
                Assert.That(root.transform.parent.parent, Is.SameAs(staging));
                if (reason == "stop")
                {
                    Assert.That(player.Stop(handle), Is.True);
                }
                else if (reason == "expired")
                {
                    now = 1d;
                    player.Tick(0f);
                }
                else
                {
                    binding.Pose = FxPoseState.ModelLoadFailed;
                    binding.Notify();
                }
            }

            binding.Pose = FxPoseState.Ready;
            binding.Notify();
            Assert.That(root.transform.parent, Is.Null);
            Assert.That(staging.childCount, Is.Zero);
            Assert.That(root.activeSelf, Is.False);
            Assert.That(probe.EnableCount, Is.Zero);
            Assert.That(player.Stop(handle), Is.False);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
        }

        [Test]
        public void ExpiredStagingRejectsModelReadyBeforeTheNextTickWithoutMovingTheAnchor()
        {
            Transform staging = UseStagingRoot();
            Transform slot = MakeRoot().transform;
            slot.gameObject.SetActive(true);
            var binding = new Binding { Pose = FxPoseState.WaitingForModel, ReadyParent = slot };
            FxHandle handle = player.Play(Request(binding, duration: 1f));
            GameObject root = MakeRoot();
            var probe = root.AddComponent<FxPlayerActivationProbe>();
            loader.Borrows[0].Deliver(root);
            Assert.That(root.transform.parent.parent, Is.SameAs(staging));

            now = 1d;
            binding.Pose = FxPoseState.Ready;
            binding.Notify(); // 比下一次 Tick 先到的模型交付，不允许短暂迁到真实槽点。
            Assert.That(binding.ReadyMounts, Is.Zero);
            Assert.That(slot.childCount, Is.Zero);
            Assert.That(staging.childCount, Is.Zero);
            Assert.That(probe.EnableCount, Is.Zero);
            Assert.That(loader.Borrows[0].ReturnCount, Is.EqualTo(1));
            Assert.That(player.Stop(handle), Is.False);
        }

        [Test]
        public void FailedReplacementDoesNotStopAnAlreadyBoundFx()
        {
            Transform staging = UseStagingRoot();
            Transform current = MakeRoot().transform;
            current.gameObject.SetActive(true);
            var binding = new Binding { ReadyParent = current };
            FxHandle handle = player.Play(Request(binding, duration: 1f));
            GameObject root = MakeRoot();
            MeshRenderer renderer = root.AddComponent<MeshRenderer>();
            var probe = root.AddComponent<FxPlayerActivationProbe>();
            loader.Borrows[0].Deliver(root);
            Transform anchor = root.transform.parent;
            Assert.That(anchor.parent, Is.SameAs(current));
            binding.Pose = FxPoseState.ModelLoadFailed;
            binding.Source = false;
            binding.Notify();
            Assert.That(anchor.parent, Is.SameAs(current));
            Assert.That(root.activeSelf, Is.True);
            Assert.That(renderer.enabled, Is.False, "保留旧挂点不表示忽略新的隐身输入");
            binding.Source = true;
            binding.Notify();
            Assert.That(renderer.enabled, Is.True);
            Assert.That(probe.EnableCount, Is.EqualTo(1));
            Assert.That(loader.Borrows[0].ReturnCount, Is.Zero);
            Assert.That(staging.childCount, Is.Zero);
            Assert.That(player.Stop(handle), Is.True);
        }

        private Transform UseStagingRoot()
        {
            Transform staging = MakeRoot().transform;
            player.Close();
            player = new FxPlayer(new ResourceManager(), recycling, loader, () => now, staging);
            return staging;
        }

        private GameObject MakeRoot()
        {
            GameObject root = new GameObject("test FX");
            root.SetActive(false);
            objects.Add(root);
            return root;
        }

        private static FxRequest Request(Binding binding, float duration, double trigger = 0d)
        {
            return new FxRequest("fx/test", trigger, new FxPlaybackSettings(duration), binding);
        }

        /// <summary>记录取消动作，允许测试模拟迟到或同步交付。</summary>
        private sealed class Loader : IFxResourceLoader
        {
            internal readonly List<Pending> Borrows = new List<Pending>();
            internal GameObject SynchronousRoot;

            public Action Borrow(string address, Action<FxResourceLease> onDelivered)
            {
                var pending = new Pending(onDelivered);
                Borrows.Add(pending);
                if (SynchronousRoot != null)
                {
                    pending.Deliver(SynchronousRoot);
                }

                return () => pending.CancelCount++;
            }
        }

        /// <summary>由单个测试控制的资源回调及归还计数。</summary>
        private sealed class Pending
        {
            private readonly Action<FxResourceLease> onDelivered;
            internal int CancelCount;
            internal int ReturnCount;

            internal Pending(Action<FxResourceLease> onDelivered)
            {
                this.onDelivered = onDelivered;
            }

            internal void Deliver(GameObject root)
            {
                onDelivered(new FxResourceLease(root, () => ReturnCount++));
            }
        }

        /// <summary>只暴露当前表现输入，测试不直接操纵播放器的私有状态。</summary>
        private sealed class Binding : IFxPresentationBinding, IDisposable
        {
            private Action<FxBindingSnapshot> changed;
            private Transform outer;
            private bool waitingForInitialModel;
            internal Transform ReadyParent;
            internal int ReadyMounts;
            internal FxPoseState Pose = FxPoseState.Ready;
            internal bool Aoi = true;
            internal bool Source = true;
            internal bool Audience = true;
            internal int AudienceChecks;
            internal int AttachCount;
            internal int DetachCount;

            public bool IsAudienceAllowedAtPlay
            {
                get
                {
                    AudienceChecks++;
                    return Audience;
                }
            }

            public FxBindingSnapshot Read() => new FxBindingSnapshot(Pose, false, Vector3.zero,
                Quaternion.identity, Vector3.one, Aoi, Source);

            public IDisposable Attach(Transform outerAnchor, Action<FxBindingSnapshot> onChanged)
            {
                AttachCount++;
                outer = outerAnchor;
                changed = onChanged;
                waitingForInitialModel = Pose == FxPoseState.WaitingForModel;
                MountIfReady();
                return this;
            }

            internal void Notify()
            {
                if (waitingForInitialModel && Pose == FxPoseState.Ready)
                {
                    Transform previousOuter = outer;
                    changed?.Invoke(new FxBindingSnapshot(FxPoseState.WaitingForModel, false,
                        Vector3.zero, Quaternion.identity, Vector3.one, Aoi, Source));
                    if (outer == null || outer != previousOuter)
                    {
                        return;
                    }

                    waitingForInitialModel = false;
                }

                MountIfReady();
                changed?.Invoke(Read());
            }

            public void Dispose()
            {
                outer = null;
                changed = null;
                DetachCount++;
            }

            private void MountIfReady()
            {
                if (Pose == FxPoseState.Ready && outer != null && ReadyParent != null && outer.parent != ReadyParent)
                {
                    ReadyMounts++;
                    outer.SetParent(ReadyParent, true);
                }
            }
        }
    }
}
