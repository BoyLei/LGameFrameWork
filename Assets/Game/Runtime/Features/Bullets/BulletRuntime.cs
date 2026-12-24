#nullable enable
using System.Collections.Generic;
using LGame.Game.Entities.Motion;

namespace LGame.Game.Bullets
{
    /// <summary>一个服务器位置样本：到达时间 + 权威位置。</summary>
    public readonly struct BulletSample
    {
        public BulletSample(float arrivalTime, Vec3 position)
        {
            ArrivalTime = arrivalTime;
            Position = position;
        }

        public float ArrivalTime { get; }

        public Vec3 Position { get; }
    }

    /// <summary>子弹每帧的视觉状态。收尾期间位置冻结，只做淡出。</summary>
    public readonly struct BulletVisualState
    {
        public BulletVisualState(Vec3 position, float alpha, bool isTail, bool isTailFinished)
        {
            Position = position;
            Alpha = alpha;
            IsTail = isTail;
            IsTailFinished = isTailFinished;
        }

        public Vec3 Position { get; }

        public float Alpha { get; }

        public bool IsTail { get; }

        public bool IsTailFinished { get; }
    }

    /// <summary>
    /// 子弹运行时（设计 §8.6.6）。当前协议下客户端控制子弹移动与销毁，服务器只发创建、位置样本和销毁：
    /// 逻辑沿客户端预测轨迹推进并判定命中，视觉按服务器位置样本插值；
    /// destroy 是权威且不带最终位置，到达时立即停止逻辑，在当前视觉位置做极短收尾，
    /// 不继续造成伤害、不复活、不反向飞，也不飞向客户端预测终点。
    /// </summary>
    public sealed class BulletRuntime
    {
        private const int MaxSamples = 32;

        private readonly List<BulletSample> samples = new List<BulletSample>();
        private readonly Vec3 predictedTarget;
        private readonly float logicSpeed;
        private readonly float interpolationDelay;
        private readonly float tailDuration;

        private Vec3 lastAuthoritativePosition;
        private Vec3 visualPosition;
        private Vec3 logicPosition;
        private bool isDestroyed;
        private float destroyTime;
        private Vec3 destroyVisualPosition;
        private int hitCount;

        public BulletRuntime(
            int runtimeId,
            Vec3 spawnPosition,
            float spawnTime,
            Vec3 predictedTarget,
            float logicSpeed = 100f,
            float interpolationDelay = 0.1f,
            float tailDuration = 0.15f)
        {
            RuntimeId = runtimeId;
            this.predictedTarget = predictedTarget;
            this.logicSpeed = logicSpeed;
            this.interpolationDelay = interpolationDelay;
            this.tailDuration = tailDuration;
            lastAuthoritativePosition = spawnPosition;
            visualPosition = spawnPosition;
            logicPosition = spawnPosition;
            samples.Add(new BulletSample(spawnTime, spawnPosition));
        }

        public int RuntimeId { get; }

        public bool IsDestroyed => isDestroyed;

        public Vec3 LastAuthoritativePosition => lastAuthoritativePosition;

        public Vec3 VisualPosition => visualPosition;

        /// <summary>客户端逻辑位置：沿预测轨迹推进，命中判定用它。</summary>
        public Vec3 LogicPosition => logicPosition;

        public int HitCount => hitCount;

        public float? EarlyDestroyDistance { get; private set; }

        public bool IsTailFinished { get; private set; }

        /// <summary>服务器位置样本。已销毁的子弹拒绝迟到更新，不复活。</summary>
        public bool OnPositionSample(Vec3 position, float arrivalTime)
        {
            if (isDestroyed)
            {
                return false;
            }

            samples.Add(new BulletSample(arrivalTime, position));
            if (samples.Count > MaxSamples)
            {
                samples.RemoveAt(0);
            }

            lastAuthoritativePosition = position;
            return true;
        }

        /// <summary>服务器销毁：权威且不带最终位置。重复销毁幂等。</summary>
        public bool OnDestroy(float arrivalTime)
        {
            if (isDestroyed)
            {
                return false;
            }

            isDestroyed = true;
            destroyTime = arrivalTime;
            destroyVisualPosition = visualPosition;
            EarlyDestroyDistance = Vec3.DistanceXZ(visualPosition, predictedTarget);
            return true;
        }

        /// <summary>逻辑推进与命中判定。destroy 后立即停止：不推进、不再造成伤害。</summary>
        public bool TickLogic(float dt, Vec3 targetPosition, float hitRadius)
        {
            if (isDestroyed || hitCount > 0)
            {
                return false;
            }

            logicPosition = MoveTowardsXZ(logicPosition, predictedTarget, logicSpeed * dt);
            if (Vec3.DistanceXZ(logicPosition, targetPosition) > hitRadius)
            {
                return false;
            }

            hitCount++;
            return true;
        }

        /// <summary>渲染：按位置样本插值；销毁后停在销毁时的视觉位置做短收尾。</summary>
        public BulletVisualState Render(float now)
        {
            if (isDestroyed)
            {
                float elapsed = now - destroyTime;
                float alpha = tailDuration <= 0f ? 0f : System.Math.Clamp(1f - elapsed / tailDuration, 0f, 1f);
                IsTailFinished = elapsed >= tailDuration;
                visualPosition = destroyVisualPosition;
                return new BulletVisualState(visualPosition, alpha, true, IsTailFinished);
            }

            visualPosition = Interpolate(now - interpolationDelay);
            return new BulletVisualState(visualPosition, 1f, false, false);
        }

        private Vec3 Interpolate(float renderTime)
        {
            if (samples.Count == 1 || renderTime <= samples[0].ArrivalTime)
            {
                return samples[0].Position;
            }

            for (int i = samples.Count - 1; i > 0; i--)
            {
                BulletSample later = samples[i];
                BulletSample earlier = samples[i - 1];
                if (renderTime >= earlier.ArrivalTime && renderTime <= later.ArrivalTime)
                {
                    float span = later.ArrivalTime - earlier.ArrivalTime;
                    float t = span <= 0f ? 1f : (renderTime - earlier.ArrivalTime) / span;
                    return Vec3.Lerp(earlier.Position, later.Position, t);
                }
            }

            // 超出最后一个样本：不外推，停在最后权威位置。
            return samples[samples.Count - 1].Position;
        }

        private static Vec3 MoveTowardsXZ(Vec3 from, Vec3 to, float distance)
        {
            float dx = to.X - from.X;
            float dz = to.Z - from.Z;
            float length = System.MathF.Sqrt(dx * dx + dz * dz);
            if (length <= 1e-6f || distance >= length)
            {
                return new Vec3(to.X, from.Y, to.Z);
            }

            float t = distance / length;
            return new Vec3(from.X + dx * t, from.Y, from.Z + dz * t);
        }
    }
}
