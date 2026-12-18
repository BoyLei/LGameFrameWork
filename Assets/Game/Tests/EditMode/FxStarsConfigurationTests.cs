using System;
using LGame.Game.Entities;
using LGame.Game.Views;
using NUnit.Framework;
using UnityEngine;

namespace LGame.Game.Tests
{
    public sealed class FxStarsConfigurationTests
    {
        [Test]
        public void ActualStarsBulletConvertsAllThreeUnitsIndependently()
        {
            FxStarsConfiguration config = FxStarsConfiguration.ParseStageTrackClip(@"{""EffectName"":""Fx_JieLZ_SZ_Boss_Skill01_wuqi_xiaoshi"",""EffectPath"":""Fx_JieLZ_SZ_Boss_Skill01_wuqi_xiaoshi"",""FxDuration"":1500,""IsCameraImpulse"":false,""IsCamaeraOffset"":false,""ControlActivation"":true,""postPlayback"":2,""ControlPlayableDirectors"":true,""ControlParticleSystems"":true,""ControlTimeControl"":true,""ControlChildren"":false,""RandomSpeed"":2058,""config"":{""HangPoint"":""Root"",""IsAll"":true,""IsSyncBreak"":true,""IsChangeCancel"":false,""IsFaceToBuilder"":false,""IsFaceToCamera"":false,""IsFollowMove"":true,""IsFollowRot"":true,""IsFollowLoop"":false,""IsFollowOwnerHide"":false,""IsFollowOwnerScale"":0,""IsLoop"":false,""XOffset"":0,""YOffset"":20,""ZOffset"":0,""XOffsetTowards"":90,""YOffsetTowards"":0,""ZOffsetTowards"":0,""XScale"":100,""YScale"":100,""ZScale"":100},""Start"":66,""End"":1866,""Duration"":1799,""ClipIn"":0,""clipCaps"":0,""Index"":0,""SpeedMultiplier"":1.0}");
            Assert.That(config.StageStartSeconds, Is.EqualTo(0.066f).Within(0.0001f));
            Assert.That(config.StageEndSeconds, Is.EqualTo(1.866f).Within(0.0001f));
            Assert.That(config.Playback.DurationSeconds, Is.EqualTo(1.799f).Within(0.0001f));
            Assert.That(config.SourceFxDurationMilliseconds, Is.EqualTo(1500));
            Assert.That(config.Playback.EstimatedResourceDurationSeconds, Is.Zero);
            Assert.That(config.LocalOffset, Is.EqualTo(new Vector3(0f, 0.2f, 0f)));
            Assert.That(config.LocalEulerOffset, Is.EqualTo(new Vector3(90f, 0f, 0f)));
            Assert.That(config.ScaleMultiplier, Is.EqualTo(Vector3.one));
            Assert.That(config.Rotation, Is.EqualTo(FxFollowingRotation.Socket));
        }

        [Test]
        public void ExplicitClipInIsAnIndependentOrdinaryFxRequestInput()
        {
            FxStarsConfiguration config = FxStarsConfiguration.ParseStageTrackClip(@"{""EffectName"":""Fx_YouZ_Skill_07_02"",""EffectPath"":""Fx_YouZ_Skill_07_02"",""FxDuration"":5000,""IsCameraImpulse"":false,""IsCamaeraOffset"":false,""ControlActivation"":true,""postPlayback"":2,""ControlPlayableDirectors"":true,""ControlParticleSystems"":true,""ControlTimeControl"":true,""ControlChildren"":false,""RandomSpeed"":4088,""config"":{""HangPoint"":""Root"",""IsAll"":true,""IsSyncBreak"":true,""IsChangeCancel"":false,""IsFaceToBuilder"":false,""IsFaceToCamera"":false,""IsFollowMove"":false,""IsFollowRot"":false,""IsFollowLoop"":false,""IsFollowOwnerHide"":false,""IsFollowOwnerScale"":0,""IsLoop"":false,""XOffset"":0,""YOffset"":0,""ZOffset"":0,""XOffsetTowards"":0,""YOffsetTowards"":0,""ZOffsetTowards"":0,""XScale"":100,""YScale"":100,""ZScale"":100},""Start"":516,""End"":1100,""Duration"":583,""ClipIn"":216,""clipCaps"":0,""Index"":2,""SpeedMultiplier"":1.0}");
            var request = new FxRequest("caller/verified-address", 12d, config.Playback, Vector3.zero, Quaternion.identity);
            Assert.That(request.Playback.ClipInSeconds, Is.EqualTo(0.216f).Within(0.0001f));
            Assert.That(request.TriggerTimeSeconds, Is.EqualTo(12d));
            Assert.That(request.Playback.EmissionDelaySeconds, Is.Zero);
            Assert.That(request.Playback.RestartWhenSeekUnsupported, Is.False);
        }

        [Test]
        public void MissingFieldsUseSourceDefaultsButExplicitFalseAndZeroAreRetained()
        {
            const string basic = @"{""EffectName"":""fixture"",""EffectPath"":""fixture"",""Duration"":1000,""config"":{}}";
            const string explicitValues = @"{""EffectName"":""fixture"",""EffectPath"":""fixture"",""Duration"":1000,""config"":{""IsAll"":false,""IsSyncBreak"":false,""XScale"":0,""IsFollowOwnerScale"":1,""IsFaceToBuilder"":true,""IsFaceToCamera"":true}}";
            FxStarsConfiguration defaults = FxStarsConfiguration.ParseStageTrackClip(basic);
            FxStarsConfiguration selected = FxStarsConfiguration.ParseStageTrackClip(explicitValues);
            Assert.That(defaults.Playback.Speed, Is.EqualTo(1f));
            Assert.That(defaults.SocketId, Is.EqualTo("Root"));
            Assert.That(defaults.ScaleMultiplier, Is.EqualTo(Vector3.one));
            Assert.That(defaults.Audience, Is.EqualTo(FxWorldAudience.Everyone));
            Assert.That(defaults.StopWhenBroken, Is.True);
            Assert.That(selected.Audience, Is.EqualTo(FxWorldAudience.CasterOrOwner));
            Assert.That(selected.StopWhenBroken, Is.False);
            Assert.That(selected.ScaleMultiplier, Is.EqualTo(new Vector3(0, 1, 1)));
            Assert.That(selected.BodyScale, Is.EqualTo(FxFollowingBodyScale.Snapshot));
            Assert.That(selected.Rotation, Is.EqualTo(FxFollowingRotation.FaceCamera));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ConfiguredPlayTerminatesCleanlyWhenBorrowFails(bool synchronousFailure)
        {
            FxStarsConfiguration config = FxStarsConfiguration.ParseStageTrackClip(
                @"{""EffectName"":""fx"",""EffectPath"":""fx"",""Duration"":1000,""config"":{}}");
            var loader = new FailingLoader(synchronousFailure);
            var player = new FxPlayer(null, null, loader, () => 0d);
            FxHandle handle = player.Play(new FxRequest("caller/validated", 0d,
                config.Playback, Vector3.zero, Quaternion.identity));
            if (!synchronousFailure)
            {
                Assert.That(player.TryObserveEnd(handle, _ => loader.EndCount++), Is.True);
                loader.Resolve();
                Assert.That(loader.EndCount, Is.EqualTo(1));
            }

            Assert.That(player.TryObserveEnd(handle, _ => loader.EndCount++), Is.False);
            Assert.That(player.Stop(handle), Is.False);
            player.Close();
            Assert.That(loader.CancelCount, Is.Zero, "A completed failure must not be cancelled again.");
        }

        private sealed class FailingLoader : IFxResourceLoader
        {
            private readonly bool synchronous;
            private Action<FxResourceLease> completion;
            internal int CancelCount;
            internal int EndCount;

            internal FailingLoader(bool synchronous) => this.synchronous = synchronous;

            public Action Borrow(string address, Action<FxResourceLease> onDelivered)
            {
                completion = onDelivered;
                if (synchronous)
                {
                    Resolve();
                }

                return () => CancelCount++;
            }

            internal void Resolve() => completion(null);
        }

        [Test]
        public void InvalidSpeedCameraAndEffectOwnedZeroDurationAreNotSilentlyConverted()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => FxStarsConfiguration.ParseStageTrackClip(
                @"{""EffectName"":""fx"",""EffectPath"":""fx"",""Duration"":1000,""SpeedMultiplier"":0,""config"":{}}"));
            Assert.Throws<ArgumentException>(() => FxStarsConfiguration.ParseStageTrackClip(
                @"{""EffectName"":""fx"",""EffectPath"":""fx"",""Duration"":1000,""IsCameraImpulse"":true,""config"":{}}"));
            // Bullet_117022 命中效果内嵌样本：这不是阶段播放轨。
            Assert.Throws<ArgumentOutOfRangeException>(() => FxStarsConfiguration.ParseStageTrackClip(
                @"{""EffectName"":""FX_BoY_Boss_attack02_zhaozi_loop"",""EffectPath"":""FX_BoY_Boss_attack02_zhaozi_loop"",""Duration"":0,""config"":{""IsLoop"":false}}"));
        }
    }
}
