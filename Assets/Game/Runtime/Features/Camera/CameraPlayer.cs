using System;
using System.Collections.Generic;
using UnityEngine;

namespace LGame.Game.Cameras
{
    /// <summary>只计算临时相机位移；最终 Camera 由上层在算完基础位姿后一次写入。</summary>
    public sealed class CameraPlayer
    {
        private readonly Func<double> now;
        private readonly List<Effect> effects = new List<Effect>();

        /// <param name="now">单调递增且有限的时钟，单位为秒。</param>
        public CameraPlayer(Func<double> now)
        {
            this.now = now ?? throw new ArgumentNullException(nameof(now));
        }

        public sealed class Handle
        {
            internal Handle() { }
        }

        private readonly struct Effect
        {
            public readonly Handle Handle;
            public readonly double Start;
            public readonly float Duration;
            public readonly Vector3 Displacement;
            public readonly float ShakeFrequency;

            public Effect(Handle handle, double start, float duration, Vector3 displacement, float shakeFrequency)
            {
                Handle = handle;
                Start = start;
                Duration = duration;
                Displacement = displacement;
                ShakeFrequency = shakeFrequency;
            }
        }

        public Handle PlayShake(Vector3 localAmplitude, float frequencyHz, float durationSeconds)
        {
            RequirePositiveFinite(frequencyHz, nameof(frequencyHz));
            return Add(localAmplitude, durationSeconds, frequencyHz);
        }

        public Handle PlayOffset(Vector3 localDisplacement, float durationSeconds)
        {
            return Add(localDisplacement, durationSeconds, 0f);
        }

        public bool Stop(Handle handle)
        {
            for (int i = 0; i < effects.Count; i++)
            {
                if (ReferenceEquals(effects[i].Handle, handle))
                {
                    effects.RemoveAt(i);
                    return true;
                }
            }

            return false;
        }

        public void Clear()
        {
            effects.Clear();
        }

        public Vector3 SampleLocalOffset()
        {
            double sampleTime = now();
            if (double.IsNaN(sampleTime) || double.IsInfinity(sampleTime))
            {
                return Vector3.zero;
            }

            Vector3 offset = Vector3.zero;
            int kept = 0;
            for (int i = 0; i < effects.Count; i++)
            {
                Effect effect = effects[i];
                double elapsed = sampleTime - effect.Start;
                if (elapsed >= effect.Duration)
                {
                    continue;
                }

                effects[kept++] = effect;
                if (elapsed <= 0d)
                {
                    continue;
                }

                double progress = elapsed / effect.Duration;
                if (effect.ShakeFrequency == 0f)
                {
                    // 候选默认：中点达峰值，在起点、结束点的速度与位移都为零。
                    float envelope = (float)(0.5d - 0.5d * Math.Cos(2d * Math.PI * progress));
                    offset += effect.Displacement * envelope;
                }
                else
                {
                    // 候选默认：确定性振荡、三轴不同相位，线性衰减。
                    double phase = 2d * Math.PI * effect.ShakeFrequency * elapsed;
                    float decay = (float)(1d - progress);
                    Vector3 amplitude = effect.Displacement;
                    offset += new Vector3(
                        amplitude.x * (float)Math.Sin(phase),
                        amplitude.y * (float)Math.Sin(phase * 1.37d),
                        amplitude.z * (float)Math.Sin(phase * 0.73d)) * decay;
                }
            }

            if (kept < effects.Count)
            {
                effects.RemoveRange(kept, effects.Count - kept);
            }

            return offset;
        }

        public Pose Compose(Pose basePose)
        {
            return new Pose(basePose.position + basePose.rotation * SampleLocalOffset(), basePose.rotation);
        }

        private Handle Add(Vector3 displacement, float duration, float shakeFrequency)
        {
            RequirePositiveFinite(duration, nameof(duration));
            if (!IsFinite(displacement.x) || !IsFinite(displacement.y) || !IsFinite(displacement.z))
            {
                throw new ArgumentOutOfRangeException(nameof(displacement));
            }

            double start = now();
            if (double.IsNaN(start) || double.IsInfinity(start))
            {
                throw new InvalidOperationException("Camera clock must return finite seconds.");
            }

            var handle = new Handle();
            effects.Add(new Effect(handle, start, duration, displacement, shakeFrequency));
            return handle;
        }

        private static void RequirePositiveFinite(float value, string name)
        {
            if (value <= 0f || !IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(name);
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
