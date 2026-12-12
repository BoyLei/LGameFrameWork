#nullable enable
using System.Collections.Generic;

namespace LGame.Game.Entities.Motion
{
    /// <summary>位移请求种类。锁期间一律先记 pending，解锁后再执行。</summary>
    public enum DisplacementKind
    {
        Knockback,
        SkillMove,
        Blink
    }

    /// <summary>一次位移请求：目标 XZ 与时长；时长不大于 0 表示瞬时到位（闪现）。</summary>
    public readonly struct DisplacementRequest
    {
        public DisplacementRequest(DisplacementKind kind, Vec3 target, float duration)
        {
            Kind = kind;
            Target = target;
            Duration = duration;
        }

        public DisplacementKind Kind { get; }

        public Vec3 Target { get; }

        public float Duration { get; }
    }

    /// <summary>
    /// 位移被挂起（锁、技能激活、强制位移进行中）时保存服务器数据的缓冲区。
    /// 普通坐标、强同步、技能原点、路径都只保留最新值；位移请求按到达顺序排队。
    /// </summary>
    public sealed class ServerCorrectionBuffer
    {
        private readonly List<DisplacementRequest> displacements = new List<DisplacementRequest>();
        private bool hasServerPosition;
        private Vec3 serverPosition;
        private bool hasStrongSync;
        private Vec3 strongSyncPosition;
        private long strongSyncSequence;
        private bool hasSkillOrigin;
        private Vec3 skillOrigin;
        private float skillDuration;
        private long skillOriginSequence;
        private bool hasPath;
        private Vec3[] pathPoints = System.Array.Empty<Vec3>();

        public bool HasServerPosition => hasServerPosition;

        public Vec3 ServerPosition => serverPosition;

        public bool HasStrongSync => hasStrongSync;

        public Vec3 StrongSyncPosition => strongSyncPosition;

        public long StrongSyncSequence => strongSyncSequence;

        public bool HasSkillOrigin => hasSkillOrigin;

        public Vec3 SkillOrigin => skillOrigin;

        public float SkillDuration => skillDuration;

        public long SkillOriginSequence => skillOriginSequence;

        public bool HasPath => hasPath;

        public Vec3[] PathPoints => pathPoints;

        public int PathIndex { get; private set; } = -1;

        public IReadOnlyList<DisplacementRequest> Displacements => displacements;

        public bool HasAuthoritativeCorrection => hasStrongSync || hasSkillOrigin;

        public bool HasAny => hasServerPosition || hasStrongSync || hasSkillOrigin || hasPath || PathIndex >= 0 || displacements.Count > 0;

        public void StoreServerPosition(Vec3 position)
        {
            serverPosition = position;
            hasServerPosition = true;
        }

        public void StoreStrongSync(Vec3 position, long sequence)
        {
            strongSyncPosition = position;
            strongSyncSequence = sequence;
            hasStrongSync = true;
        }

        public void StoreSkillOrigin(Vec3 origin, float duration, long sequence)
        {
            skillOrigin = origin;
            skillDuration = duration;
            skillOriginSequence = sequence;
            hasSkillOrigin = true;
        }

        public void StorePath(Vec3[] points)
        {
            if (hasPath)
            {
                // 替换数组时，已经与旧数组配对的 index 一并失效。
                PathIndex = -1;
            }

            pathPoints = points;
            hasPath = true;
        }

        /// <summary>保存挂起期间收到的 index，关联当前数组或随后收到的第一个数组。</summary>
        public void StorePathIndex(int index) => PathIndex = index;

        public void EnqueueDisplacement(DisplacementRequest request) => displacements.Add(request);

        public void DropDisplacements() => displacements.Clear();

        /// <summary>丢弃挂起期间记录的路点数组及 index。</summary>
        public void DropPath()
        {
            hasPath = false;
            pathPoints = System.Array.Empty<Vec3>();
            PathIndex = -1;
        }

        public void Clear()
        {
            displacements.Clear();
            hasServerPosition = false;
            serverPosition = Vec3.Zero;
            hasStrongSync = false;
            strongSyncPosition = Vec3.Zero;
            strongSyncSequence = 0;
            hasSkillOrigin = false;
            skillOrigin = Vec3.Zero;
            skillDuration = 0f;
            skillOriginSequence = 0;
            DropPath();
        }
    }
}
