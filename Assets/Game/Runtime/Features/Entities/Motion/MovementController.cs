#nullable enable
using System;
using System.Collections.Generic;

namespace LGame.Game.Entities.Motion
{
    /// <summary>
    /// 客户端移动仲裁者（设计 §8.6.2 / §8.6.8）。所有移动消息都从这里进入：
    /// 状态坐标、强同步、路点数组、路径 index、技能释放、原子锁、击退/技能位移/闪现、摇杆输入。
    /// 它是 ClientPosition 的唯一写者：位置写入只走 <see cref="WriteClientPositionXZ"/>，
    /// Y 恒由地形 provider 采样。它不读 VisualPosition，也不引用任何表现类型，
    /// 只通过 <see cref="IVisualCorrectionSink"/> 把校正意图交给 ViewSync。
    /// </summary>
    public sealed class MovementController : IMotionSnapshotSource
    {
        private sealed class ClientPositionToken : IClientPositionWriter
        {
        }

        private struct ActiveDisplacement
        {
            public DisplacementRequest Request;
            public Vec3 Origin;
            public float Elapsed;
        }

        private readonly EntityMotion motion;
        private readonly PathFollower pathFollower = new PathFollower();
        private readonly ServerCorrectionBuffer pending = new ServerCorrectionBuffer();
        private readonly List<IMovementObserver> observers = new List<IMovementObserver>();
        private readonly Queue<DisplacementRequest> displacementQueue = new Queue<DisplacementRequest>();
        private readonly ITerrainHeightProvider terrain;
        private readonly ClientPositionToken clientPositionToken = new ClientPositionToken();

        private IVisualCorrectionSink? visualSink;
        private MovementState state = MovementState.Normal;
        private ActiveDisplacement activeDisplacement;
        private bool hasActiveDisplacement;
        private Vec3 joystickDirection;
        private bool hasJoystickInput;
        private float moveSpeed = 5f;
        private float joystickSpeed = 5f;
        private float skillRemaining;
        private float lastSkillCastTime;
        private bool isFreshEntry = true;
        private long tick;
        private long ingressSequence;
        private long lastPathArraySequence;
        private long lastIndexSequence;
        private int lastIndexValue = -1;
        private Vec3[]? stagedPathPoints;
        private int discardedInputCount;

        public MovementController(EntityMotion motion, ITerrainHeightProvider terrain)
        {
            this.motion = motion ?? throw new ArgumentNullException(nameof(motion));
            this.terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
            motion.BindClientPositionWriter(clientPositionToken);
        }

        public MovementState State => state;

        public bool IsLocked => state == MovementState.Locked;

        public bool IsMovementSuspended => state != MovementState.Normal;

        public PathFollower Path => pathFollower;

        public ServerCorrectionBuffer Pending => pending;

        public bool HasActiveDisplacement => hasActiveDisplacement;

        public bool HasJoystickInput => hasJoystickInput;

        public int DiscardedInputCount => discardedInputCount;

        public long TickCount => tick;

        public float LastSkillCastTime => lastSkillCastTime;

        public int ObserverCount => observers.Count;

        /// <summary>路径跟随速度（米/秒）。不按队列长度加速。</summary>
        public float MoveSpeed
        {
            get => moveSpeed;
            set => moveSpeed = value;
        }

        public float JoystickSpeed
        {
            get => joystickSpeed;
            set => joystickSpeed = value;
        }

        public void AttachVisualSink(IVisualCorrectionSink sink)
        {
            if (sink == null)
            {
                throw new ArgumentNullException(nameof(sink));
            }

            if (visualSink != null)
            {
                throw new InvalidOperationException("视觉校正接收方已绑定。");
            }

            visualSink = sink;
        }

        public void Subscribe(IMovementObserver observer)
        {
            if (observer == null)
            {
                throw new ArgumentNullException(nameof(observer));
            }

            if (!observers.Contains(observer))
            {
                observers.Add(observer);
            }
        }

        public void Unsubscribe(IMovementObserver observer) => observers.Remove(observer);

        public MotionSnapshot GetSnapshot() =>
            new MotionSnapshot(motion.ClientPosition, motion.MoveMode, state == MovementState.Locked);

        /// <summary>实体创建或 AOI 首次进入时的初始放置。</summary>
        public void Initialize(Vec3 xzPosition)
        {
            WriteClientPositionXZ(xzPosition.X, xzPosition.Z);
            isFreshEntry = true;
            visualSink?.NotifyCorrection(CorrectionKind.InitialPlacement, motion.ClientPosition);
            UpdateMoveMode();
        }

        /// <summary>状态坐标：无时间戳，最新值覆盖旧值；锁期间只存 pending。</summary>
        public void OnServerPosition(Vec3 position)
        {
            ingressSequence++;
            motion.ApplyServerPosition(position);

            if (IsMovementSuspended)
            {
                pending.StoreServerPosition(position);
                Publish(MovementEventKind.ServerPositionPending, "移动被挂起，只存 pending", position);
                return;
            }

            if (pathFollower.HasActiveSegment || hasJoystickInput)
            {
                Publish(MovementEventKind.ServerPositionIgnored, "存在更高优先级的移动，不做校正", position);
                return;
            }

            ApplyServerPositionCorrection(position);
        }

        /// <summary>强同步：权威纠错，取消路径与技能位移补间；锁期间只存 pending。</summary>
        public void OnStrongSync(Vec3 position)
        {
            ingressSequence++;
            motion.ApplyServerPosition(position);

            if (state == MovementState.Locked)
            {
                pending.StoreStrongSync(position, ingressSequence);
                Publish(MovementEventKind.StrongSyncPending, "锁期间只存 pending", position);
                return;
            }

            pending.Clear();
            ApplyStrongSync(position);
        }

        /// <summary>路点数组：不带版本号；首次/换路径等同一批 index 到达后再应用。</summary>
        public void OnPathPoints(Vec3[] points)
        {
            ingressSequence++;

            if (points.Length == 0)
            {
                pending.DropPath();
                ClearStagedPath();
                ApplyPathPoints(points);
                return;
            }

            if (IsMovementSuspended)
            {
                pending.StorePath(points);
                Publish(MovementEventKind.PathPending, "移动被挂起，只存 pending", motion.ClientPosition);
                return;
            }

            ApplyOrStagePath(points);
        }

        private void ApplyOrStagePath(Vec3[] points, int pairedIndex = -1)
        {
            PathMergePreview preview = pathFollower.Preview(points);
            if (preview == PathMergePreview.Stale)
            {
                Publish(MovementEventKind.PathStaleDropped, "旧路径副本，丢弃数组", motion.ClientPosition);
                return;
            }

            if (preview == PathMergePreview.FirstEntry || preview == PathMergePreview.Different)
            {
                if (pairedIndex >= 0 || pathFollower.CachedIndexBeforePath >= 0)
                {
                    // index 先到：直接按缓存 index 应用。
                    ApplyPathPoints(points, pairedIndex);
                    return;
                }

                // 路点先到：等同一批 index 决定当前目标；期间保持当前段不动。
                stagedPathPoints = points;
                Publish(MovementEventKind.PathAwaitingIndex, "路点数组先到，等 index 再应用", motion.ClientPosition);
                return;
            }

            // 同路径和后缀不需要新 index 就能合并。
            ClearStagedPath();
            ApplyPathPoints(points, pairedIndex);
        }

        /// <summary>路径 index：服务器当前目标点的下标；先于路径时缓存，路径先到时触发应用。</summary>
        public void OnPathIndex(int index)
        {
            ingressSequence++;
            lastIndexSequence = ingressSequence;
            lastIndexValue = index;

            if (index < 0)
            {
                pending.DropPath();
                ClearStagedPath();
                if (pathFollower.HasPath)
                {
                    pathFollower.Clear("server-index-stop");
                    UpdateMoveMode();
                    Publish(MovementEventKind.PathCleared, "服务器 index=-1，停止路径", motion.ClientPosition, index);
                }
                else
                {
                    pathFollower.CacheIndexBeforePath(index);
                    Publish(MovementEventKind.PathIndexCached, "index 先于路径到达，缓存等待路径", motion.ClientPosition, index);
                }

                return;
            }

            if (IsMovementSuspended)
            {
                pending.StorePathIndex(index);
                Publish(MovementEventKind.PathIndexCached, "移动被挂起，缓存路径 index", motion.ClientPosition, index);
                return;
            }

            if (stagedPathPoints != null)
            {
                Vec3[] points = stagedPathPoints;
                ClearStagedPath();
                ApplyPathPoints(points, index);
                return;
            }

            if (!pathFollower.HasPath)
            {
                pathFollower.CacheIndexBeforePath(index);
                Publish(MovementEventKind.PathIndexCached, "index 先于路径到达，缓存等待路径", motion.ClientPosition, index);
                return;
            }

            IndexApplyResult result = pathFollower.ApplyServerIndex(index);
            if (result == IndexApplyResult.Applied)
            {
                Publish(MovementEventKind.PathIndexApplied, "只更新裁剪提示，当前段保持", motion.ClientPosition, index);
            }
            else if (result == IndexApplyResult.CachedForReplan)
            {
                Publish(MovementEventKind.PathIndexCached, "延后重规划期间 index 先存给新路径", motion.ClientPosition, index);
            }
            else
            {
                Publish(MovementEventKind.PathIndexIgnored, $"index 未前进：{result}", motion.ClientPosition, index);
            }
        }

        /// <summary>
        /// 技能释放：最高优先级。SkillOrigin 的 XZ 先校正 ClientPosition，再由 ViewSync 按视觉误差
        /// 决定是否对齐；技能逻辑立即开始，不等待走路。锁已生效时不移动、不做视觉追赶。
        /// </summary>
        public void OnSkillCast(SkillCastMessage message)
        {
            ingressSequence++;
            motion.ApplySkillOrigin(message.Origin);
            lastSkillCastTime = message.CastTime;

            if (state == MovementState.Locked)
            {
                pending.StoreSkillOrigin(message.Origin, message.Duration, ingressSequence);
                visualSink?.NotifySkillActivationDeferred(message.Origin);
                Publish(MovementEventKind.SkillDegradedWhileLocked, "锁已生效：不移动、不追赶，等待解锁或服务器强同步", message.Origin);
                return;
            }

            ActivateSkill(message.Origin, message.Duration);
            if (message.AppliesLock)
            {
                SetLocked(true);
            }
        }

        /// <summary>击退、技能位移、闪现：锁或挂起期间只记 pending，解锁后按到达顺序执行。</summary>
        public void RequestDisplacement(DisplacementRequest request)
        {
            ingressSequence++;

            if (IsMovementSuspended)
            {
                pending.EnqueueDisplacement(request);
                Publish(MovementEventKind.DisplacementDeferred, $"位移延后：{request.Kind}", request.Target);
                return;
            }

            displacementQueue.Enqueue(request);
            StartNextDisplacementIfIdle();
            UpdateMoveMode();
        }

        /// <summary>原子锁开始/结束。锁期间任何位移都不允许。</summary>
        public void SetLocked(bool locked)
        {
            if (locked)
            {
                if (state == MovementState.Locked)
                {
                    return;
                }

                pathFollower.Clear("lock");
                ClearStagedPath();
                CancelActiveDisplacement("lock");
                DiscardJoystickInput();
                skillRemaining = 0f;
                state = MovementState.Locked;
                UpdateMoveMode();
                visualSink?.NotifyLockStarting();
                Publish(MovementEventKind.LockStarted, "锁开始：位移全部停止，ViewSync 冻结", motion.ClientPosition);
                return;
            }

            if (state != MovementState.Locked)
            {
                return;
            }

            state = MovementState.Normal;
            visualSink?.SetFrozen(false);
            Publish(MovementEventKind.LockEnded, "解锁：应用 pending", motion.ClientPosition);
            ApplyPendingAndResume();
        }

        public void SetJoystickInput(Vec3 direction)
        {
            if (IsMovementSuspended)
            {
                discardedInputCount++;
                Publish(MovementEventKind.InputDiscarded, "移动被挂起，摇杆输入丢弃", direction);
                return;
            }

            if (direction.LengthXZ <= 1e-4f)
            {
                hasJoystickInput = false;
                joystickDirection = Vec3.Zero;
                UpdateMoveMode();
                return;
            }

            if (pathFollower.HasPath)
            {
                // 摇杆是显式的移动源切换，允许打断路径（与 index 更新不同）。
                pathFollower.Clear("joystick");
            }

            ClearStagedPath();
            hasJoystickInput = true;
            joystickDirection = direction;
            UpdateMoveMode();
        }

        /// <summary>固定逻辑 tick：推进路径、摇杆或强制位移；锁期间不移动。</summary>
        public void Tick(float dt)
        {
            tick++;

            switch (state)
            {
                case MovementState.Locked:
                    return;
                case MovementState.Forced:
                    AdvanceDisplacement(dt);
                    return;
                case MovementState.SkillActivation:
                    skillRemaining -= dt;
                    if (skillRemaining <= 0f)
                    {
                        EndSkill();
                    }

                    return;
            }

            if (pathFollower.HasActiveSegment)
            {
                int deferredAppliedBefore = pathFollower.DeferredReplanAppliedCount;
                PathAdvanceResult result = pathFollower.Advance(moveSpeed * dt);
                if (result != PathAdvanceResult.NoSegment)
                {
                    WriteClientPositionXZ(pathFollower.Position.X, pathFollower.Position.Z);
                    ConsumeFreshEntry();
                }

                if (pathFollower.DeferredReplanAppliedCount != deferredAppliedBefore)
                {
                    Publish(MovementEventKind.PathReplanned, "安全点接入延后重规划", motion.ClientPosition, pathFollower.SegmentTargetIndex);
                }

                if (result == PathAdvanceResult.Completed)
                {
                    Publish(MovementEventKind.PathCompleted, "路径走完", motion.ClientPosition);
                }

                UpdateMoveMode();
                return;
            }

            if (hasJoystickInput)
            {
                float length = joystickDirection.LengthXZ;
                float step = joystickSpeed * dt;
                float x = motion.ClientPosition.X + joystickDirection.X / length * step;
                float z = motion.ClientPosition.Z + joystickDirection.Z / length * step;
                WriteClientPositionXZ(x, z);
                ConsumeFreshEntry();
                UpdateMoveMode();
            }
        }

        /// <summary>池化重置：清理路径、锁、pending、位移队列、订阅状态。</summary>
        public void Reset()
        {
            pathFollower.Reset();
            ClearStagedPath();
            pending.Clear();
            displacementQueue.Clear();
            hasActiveDisplacement = false;
            activeDisplacement = default;
            state = MovementState.Normal;
            hasJoystickInput = false;
            joystickDirection = Vec3.Zero;
            skillRemaining = 0f;
            lastSkillCastTime = 0f;
            discardedInputCount = 0;
            ingressSequence = 0;
            lastPathArraySequence = 0;
            lastIndexSequence = 0;
            lastIndexValue = -1;
            tick = 0;
            observers.Clear();
            motion.ResetAuthoritativeState();
            WriteClientPositionXZ(0f, 0f);
            isFreshEntry = true;
            visualSink?.Reset();
            UpdateMoveMode();
        }

        private void ActivateSkill(Vec3 origin, float duration)
        {
            // 技能最高优先级：取消旧路径与进行中的位移补间。
            pathFollower.Clear("skill");
            ClearStagedPath();
            CancelActiveDisplacement("skill");

            float logicalError = Vec3.DistanceXZ(motion.ClientPosition, origin);
            WriteClientPositionXZ(origin.X, origin.Z);
            ConsumeFreshEntry();
            visualSink?.NotifySkillActivation(origin);
            skillRemaining = duration;
            state = MovementState.SkillActivation;
            UpdateMoveMode();
            Publish(MovementEventKind.SkillActivated, $"技能立即开始，逻辑误差 {logicalError:F3}m", origin);
        }

        private void ApplyPendingSkillOrigin()
        {
            Vec3 origin = pending.SkillOrigin;
            float duration = pending.SkillDuration;

            pathFollower.Clear("skill-pending");
            ClearStagedPath();
            CancelActiveDisplacement("skill-pending");

            float logicalError = Vec3.DistanceXZ(motion.ClientPosition, origin);
            WriteClientPositionXZ(origin.X, origin.Z);
            ConsumeFreshEntry();
            visualSink?.NotifySkillActivation(origin);
            skillRemaining = duration;
            state = MovementState.SkillActivation;
            UpdateMoveMode();
            Publish(MovementEventKind.SkillActivated, $"锁期间到达的技能在解锁后校正，逻辑误差 {logicalError:F3}m", origin);
        }

        private void ApplyStrongSync(Vec3 position)
        {
            // 强同步是纠错：取消路径、技能位移补间和排队中的位移命令。
            pathFollower.Clear("strong-sync");
            ClearStagedPath();
            displacementQueue.Clear();
            CancelActiveDisplacement("strong-sync");
            skillRemaining = 0f;
            state = MovementState.Normal;

            WriteClientPositionXZ(position.X, position.Z);
            ConsumeFreshEntry();
            visualSink?.NotifyCorrection(CorrectionKind.StrongSync, motion.ClientPosition);
            UpdateMoveMode();
            Publish(MovementEventKind.StrongSyncApplied, "权威校正，取消路径与位移补间", position);
        }

        private void ApplyServerPositionCorrection(Vec3 position)
        {
            WriteClientPositionXZ(position.X, position.Z);
            ConsumeFreshEntry();
            visualSink?.NotifyCorrection(CorrectionKind.ServerCorrection, motion.ClientPosition);
            UpdateMoveMode();
            Publish(MovementEventKind.ServerPositionApplied, "Idle 校正，最新值覆盖旧值", position);
        }

        private void ApplyPathPoints(Vec3[] points) => ApplyPathPoints(points, -1);

        private void ApplyPathPoints(Vec3[] points, int forcedIndex)
        {
            int indexHint = forcedIndex;
            if (indexHint < 0)
            {
                indexHint = pathFollower.CachedIndexBeforePath;
                if (indexHint < 0 && lastIndexSequence > lastPathArraySequence)
                {
                    // index 消息先于本次数组到达：它属于这条新数组，只作进度参考。
                    indexHint = lastIndexValue;
                }
            }

            lastPathArraySequence = ingressSequence;
            PathMergeResult result = pathFollower.ApplyPath(
                points,
                indexHint,
                motion.ClientPosition,
                motion.HasServerPosition,
                motion.ServerPosition,
                isFreshEntry);

            if (result.RequiresPositionSnap)
            {
                // 首次进入：落在服务器坐标，再走向 index 目标点；首次出现不算瞬移。
                WriteClientPositionXZ(result.SnapPosition.X, result.SnapPosition.Z);
                visualSink?.NotifyCorrection(CorrectionKind.InitialPlacement, motion.ClientPosition);
                pathFollower.BeginAt(result.EntryIndex, result.SnapPosition);
            }

            ConsumeFreshEntry();
            UpdateMoveMode();

            switch (result.Kind)
            {
                case PathMergeKind.Replanned:
                    Publish(MovementEventKind.PathReplanned, $"重规划：投影接入前方点 {result.EntryIndex}", motion.ClientPosition, result.EntryIndex);
                    break;
                case PathMergeKind.StaleDropped:
                    Publish(MovementEventKind.PathStaleDropped, "旧路径副本，丢弃数组", motion.ClientPosition);
                    break;
                case PathMergeKind.Deferred:
                    Publish(MovementEventKind.PathReplanDeferred, "新路径整体在身后：保持当前段，安全点再接入", motion.ClientPosition);
                    break;
                default:
                    Publish(MovementEventKind.PathApplied, $"路径合并：{result.Kind}", motion.ClientPosition, result.EntryIndex);
                    break;
            }
        }

        private void ClearStagedPath() => stagedPathPoints = null;

        private void ApplyPendingAndResume()
        {
            if (pending.HasAny)
            {
                bool pathCancelled = false;
                if (pending.HasAuthoritativeCorrection)
                {
                    // 权威校正按到达顺序应用，后到者覆盖先到者：没有跨协议序号时只能按到达顺序。
                    bool strongSyncFirst = pending.HasStrongSync
                        && (!pending.HasSkillOrigin || pending.StrongSyncSequence < pending.SkillOriginSequence);
                    if (strongSyncFirst)
                    {
                        ApplyStrongSync(pending.StrongSyncPosition);
                        if (pending.HasSkillOrigin)
                        {
                            ApplyPendingSkillOrigin();
                        }
                    }
                    else
                    {
                        if (pending.HasSkillOrigin)
                        {
                            ApplyPendingSkillOrigin();
                        }

                        if (pending.HasStrongSync)
                        {
                            ApplyStrongSync(pending.StrongSyncPosition);
                        }
                    }

                    pathCancelled = true;
                }
                else if (pending.HasServerPosition)
                {
                    ApplyServerPositionCorrection(pending.ServerPosition);
                }

                if (pending.HasPath && !pathCancelled)
                {
                    ApplyOrStagePath(pending.PathPoints, pending.PathIndex);
                }
                else if (!pathCancelled && pending.PathIndex >= 0)
                {
                    pathFollower.CacheIndexBeforePath(pending.PathIndex);
                }

                if (pending.HasStrongSync)
                {
                    // 强同步是纠错：挂起期间排队的位移命令一并丢弃。
                    pending.DropDisplacements();
                }

                for (int i = 0; i < pending.Displacements.Count; i++)
                {
                    displacementQueue.Enqueue(pending.Displacements[i]);
                }

                pending.Clear();
                Publish(MovementEventKind.PendingApplied, "挂起期间的 pending 已应用", motion.ClientPosition);
            }

            StartNextDisplacementIfIdle();
            UpdateMoveMode();
        }

        private void StartNextDisplacementIfIdle()
        {
            if (hasActiveDisplacement || displacementQueue.Count == 0 || state == MovementState.Locked)
            {
                return;
            }

            DisplacementRequest request = displacementQueue.Dequeue();
            pathFollower.Clear("displacement");
            ClearStagedPath();
            hasJoystickInput = false;
            joystickDirection = Vec3.Zero;

            activeDisplacement = new ActiveDisplacement
            {
                Request = request,
                Origin = motion.ClientPosition,
                Elapsed = 0f
            };
            hasActiveDisplacement = true;
            state = MovementState.Forced;
            UpdateMoveMode();
            Publish(MovementEventKind.DisplacementStarted, $"开始位移：{request.Kind}", request.Target);

            if (request.Duration <= 0f)
            {
                WriteClientPositionXZ(request.Target.X, request.Target.Z);
                visualSink?.NotifyCorrection(CorrectionKind.Teleport, motion.ClientPosition);
                FinishActiveDisplacement();
            }
        }

        private void AdvanceDisplacement(float dt)
        {
            activeDisplacement.Elapsed += dt;
            float duration = activeDisplacement.Request.Duration;
            float t = duration <= 0f ? 1f : MathF.Min(1f, activeDisplacement.Elapsed / duration);
            Vec3 origin = activeDisplacement.Origin;
            Vec3 target = activeDisplacement.Request.Target;
            float x = origin.X + (target.X - origin.X) * t;
            float z = origin.Z + (target.Z - origin.Z) * t;
            WriteClientPositionXZ(x, z);
            ConsumeFreshEntry();

            if (t >= 1f)
            {
                FinishActiveDisplacement();
            }
        }

        private void FinishActiveDisplacement()
        {
            hasActiveDisplacement = false;
            activeDisplacement = default;
            state = MovementState.Normal;
            Publish(MovementEventKind.DisplacementFinished, "位移结束", motion.ClientPosition);
            ApplyPendingAndResume();
        }

        private void EndSkill()
        {
            skillRemaining = 0f;
            state = MovementState.Normal;
            Publish(MovementEventKind.SkillEnded, "技能结束，回到普通移动", motion.ClientPosition);
            ApplyPendingAndResume();
        }

        private void CancelActiveDisplacement(string reason)
        {
            if (!hasActiveDisplacement)
            {
                return;
            }

            hasActiveDisplacement = false;
            activeDisplacement = default;
            Publish(MovementEventKind.DisplacementCancelled, $"进行中的位移被取消：{reason}", motion.ClientPosition);
        }

        private void DiscardJoystickInput()
        {
            if (!hasJoystickInput)
            {
                return;
            }

            hasJoystickInput = false;
            joystickDirection = Vec3.Zero;
            discardedInputCount++;
            Publish(MovementEventKind.InputDiscarded, "锁开始：摇杆输入丢弃", motion.ClientPosition);
        }

        /// <summary>
        /// ClientPosition 的唯一写入入口：只接收平面坐标，Y 恒由地形 provider 采样，
        /// 因此任何路径都无法手写 Y，也无法把服务器或技能消息的 Y 当成逻辑值。
        /// </summary>
        private void WriteClientPositionXZ(float x, float z)
        {
            var value = new Vec3(x, terrain.SampleHeight(x, z), z);
            motion.ApplyClientPosition(value, clientPositionToken);
        }

        private void ConsumeFreshEntry() => isFreshEntry = false;

        private void UpdateMoveMode()
        {
            MoveMode mode;
            if (state == MovementState.Locked)
            {
                mode = MoveMode.Idle;
            }
            else if (state == MovementState.Forced)
            {
                mode = MoveMode.Forced;
            }
            else if (state == MovementState.SkillActivation)
            {
                mode = MoveMode.Skill;
            }
            else if (pathFollower.HasActiveSegment)
            {
                mode = MoveMode.Path;
            }
            else if (hasJoystickInput)
            {
                mode = MoveMode.Joystick;
            }
            else
            {
                mode = MoveMode.Idle;
            }

            motion.ApplyMoveMode(mode);
        }

        private void Publish(MovementEventKind kind, string detail, Vec3 position, int index = -1)
        {
            if (observers.Count == 0)
            {
                return;
            }

            var movementEvent = new MovementEvent(kind, tick, detail, position, index);
            for (int i = 0; i < observers.Count; i++)
            {
                observers[i].OnMovementEvent(movementEvent);
            }
        }
    }
}
