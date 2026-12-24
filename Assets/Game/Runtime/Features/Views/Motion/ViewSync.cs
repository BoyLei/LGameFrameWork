#nullable enable
using System;
using LGame.Game.Entities.Motion;

namespace LGame.Game.Views.Motion
{
    /// <summary>
    /// 视觉同步：VisualPosition 与 VisualOffset 的唯一写者。它只读逻辑快照，
    /// 不写 ClientPosition；MovementController 也不读 VisualPosition，两者没有反馈环。
    /// VisualPosition = ClientPosition + VisualOffset（偏移只有 XZ），
    /// 视觉 Y 与逻辑 Y 一样来自地形 provider。
    /// </summary>
    public sealed class ViewSync : IVisualCorrectionSink
    {
        private const float SkillVisualThreshold = 0.5f;
        private const float LockAlignThreshold = 0.5f;
        private const float SmoothThreshold = 0.5f;
        private const float SnapThreshold = 3f;
        private const float OffsetEpsilon = 1e-4f;

        private readonly IMotionSnapshotSource source;
        private readonly ITerrainHeightProvider terrain;

        private Vec3 visualPosition;
        private Vec3 visualOffset;
        private CorrectionPolicy policy = CorrectionPolicy.None;
        private bool isFrozen;
        private bool isInitialized;
        private long frame;
        private float smoothRate = 12f;
        private float catchUpSpeed = 8f;
        private VisualAlignmentRecord lastSkillAlignment;

        public ViewSync(IMotionSnapshotSource source, ITerrainHeightProvider terrain)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
        }

        /// <summary>当前渲染位置，不是终点；终点是 ClientPosition。</summary>
        public Vec3 VisualPosition => visualPosition;

        /// <summary>VisualPosition - ClientPosition 的 XZ 部分；普通移动时为 0。</summary>
        public Vec3 VisualOffset => visualOffset;

        public CorrectionPolicy Policy => policy;

        public bool IsFrozen => isFrozen;

        public long FrameCount => frame;

        public long VisualWriteCount { get; private set; }

        public VisualAlignmentRecord LastSkillAlignment => lastSkillAlignment;

        /// <summary>渲染帧：读取逻辑快照，按策略更新偏移，输出当前视觉位置。</summary>
        public ViewMotionState Render(float dt)
        {
            frame++;
            MotionSnapshot snapshot = source.GetSnapshot();

            if (!isInitialized)
            {
                isInitialized = true;
                visualOffset = Vec3.Zero;
                policy = CorrectionPolicy.None;
            }

            if (isFrozen)
            {
                // 锁期间冻结：不执行视觉追赶或平滑。
                policy = CorrectionPolicy.Freeze;
            }
            else
            {
                UpdateOffset(dt);
            }

            WriteVisualPosition(snapshot.ClientPosition);
            return new ViewMotionState(visualPosition, snapshot.MoveMode, isFrozen);
        }

        public void NotifyCorrection(CorrectionKind kind, Vec3 newClientPosition)
        {
            if (!isInitialized)
            {
                return;
            }

            Vec3 previousVisual = visualPosition;
            visualOffset = new Vec3(
                previousVisual.X - newClientPosition.X,
                0f,
                previousVisual.Z - newClientPosition.Z);

            float magnitude = visualOffset.LengthXZ;
            switch (kind)
            {
                case CorrectionKind.InitialPlacement:
                case CorrectionKind.StrongSync:
                case CorrectionKind.Teleport:
                    visualOffset = Vec3.Zero;
                    policy = CorrectionPolicy.Snap;
                    break;
                case CorrectionKind.ServerCorrection:
                    if (magnitude > SnapThreshold)
                    {
                        visualOffset = Vec3.Zero;
                        policy = CorrectionPolicy.Snap;
                    }
                    else if (magnitude > SmoothThreshold)
                    {
                        policy = CorrectionPolicy.CatchUp;
                    }
                    else
                    {
                        policy = CorrectionPolicy.Smooth;
                    }

                    break;
            }

            WriteVisualPosition(newClientPosition);
        }

        public void NotifySkillActivation(Vec3 skillOrigin)
        {
            Vec3 clientPosition = source.GetSnapshot().ClientPosition;
            Vec3 previousVisual = visualPosition;
            float visualError = Vec3.DistanceXZ(previousVisual, skillOrigin);

            if (visualError <= SkillVisualThreshold)
            {
                // ≤0.5m：不做强制视觉修正，保留视觉差，解锁后按时间衰减。
                visualOffset = new Vec3(
                    previousVisual.X - clientPosition.X,
                    0f,
                    previousVisual.Z - clientPosition.Z);
                policy = CorrectionPolicy.Smooth;
                lastSkillAlignment = new VisualAlignmentRecord(visualError, VisualAlignmentKind.KeptWithinThreshold, false);
                WriteVisualPosition(clientPosition);
                return;
            }

            // >0.5m：在进入锁之前把 VisualPosition 对齐到 SkillOrigin。
            visualOffset = Vec3.Zero;
            policy = CorrectionPolicy.Snap;
            lastSkillAlignment = new VisualAlignmentRecord(visualError, VisualAlignmentKind.AlignedBeforeLock, false);
            WriteVisualPosition(clientPosition);
        }

        public void NotifySkillActivationDeferred(Vec3 skillOrigin)
        {
            float visualError = Vec3.DistanceXZ(visualPosition, skillOrigin);
            lastSkillAlignment = new VisualAlignmentRecord(visualError, VisualAlignmentKind.DeferredWhileLocked, true);
        }

        public void NotifyLockStarting()
        {
            if (visualOffset.LengthXZ > LockAlignThreshold)
            {
                // 锁前对齐：技能激活已按自身阈值处理过，这里只处理普通滞后。
                visualOffset = Vec3.Zero;
            }

            isFrozen = true;
            policy = CorrectionPolicy.Freeze;
            WriteVisualPosition(source.GetSnapshot().ClientPosition);
        }

        public void SetFrozen(bool frozen)
        {
            isFrozen = frozen;
            policy = frozen
                ? CorrectionPolicy.Freeze
                : visualOffset.LengthXZ > 0f ? CorrectionPolicy.Smooth : CorrectionPolicy.None;
        }

        public void Reset()
        {
            visualPosition = Vec3.Zero;
            visualOffset = Vec3.Zero;
            policy = CorrectionPolicy.None;
            isFrozen = false;
            isInitialized = false;
            frame = 0;
            VisualWriteCount = 0;
            lastSkillAlignment = default;
        }

        private void UpdateOffset(float dt)
        {
            float magnitude = visualOffset.LengthXZ;
            if (magnitude <= 0f)
            {
                policy = CorrectionPolicy.None;
                return;
            }

            if (policy == CorrectionPolicy.Snap)
            {
                visualOffset = Vec3.Zero;
            }
            else if (policy == CorrectionPolicy.CatchUp)
            {
                float step = catchUpSpeed * dt;
                visualOffset = magnitude <= step ? Vec3.Zero : visualOffset * ((magnitude - step) / magnitude);
            }
            else
            {
                // Smooth（以及任何未指定策略）：按时间指数衰减，不按帧数。
                float k = 1f - MathF.Exp(-smoothRate * dt);
                visualOffset = visualOffset * (1f - k);
            }

            if (visualOffset.LengthXZ < OffsetEpsilon)
            {
                visualOffset = Vec3.Zero;
                policy = CorrectionPolicy.None;
            }
        }

        private void WriteVisualPosition(Vec3 clientPosition)
        {
            float x = clientPosition.X + visualOffset.X;
            float z = clientPosition.Z + visualOffset.Z;
            visualPosition = new Vec3(x, terrain.SampleHeight(x, z), z);
            VisualWriteCount++;
        }
    }
}
