using System;

namespace LGame.Game.Animations
{
    /// <summary>使用模型无关的动作键；时间和融合均为秒，偏移由调用者明确提供。</summary>
    public readonly struct AnimationRequest
    {
        public string Key { get; }
        public double TriggerSeconds { get; }
        public float BlendSeconds { get; }
        public float SampleOffsetSeconds { get; }
        public float Speed { get; }

        public AnimationRequest(string key, double triggerSeconds, float blendSeconds,
            float sampleOffsetSeconds = 0f, float speed = 1f)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("A model-independent animation key is required.", nameof(key));
            }

            if (double.IsInfinity(triggerSeconds) || double.IsNaN(triggerSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(triggerSeconds));
            }

            if (!IsNonnegativeFinite(blendSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(blendSeconds));
            }

            if (!IsNonnegativeFinite(sampleOffsetSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(sampleOffsetSeconds));
            }

            if (!IsNonnegativeFinite(speed) || speed == 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(speed));
            }

            Key = key;
            TriggerSeconds = triggerSeconds;
            BlendSeconds = blendSeconds;
            SampleOffsetSeconds = sampleOffsetSeconds;
            Speed = speed;
        }

        internal static bool IsNonnegativeFinite(float number) =>
            number >= 0f && !float.IsInfinity(number);
    }
}
