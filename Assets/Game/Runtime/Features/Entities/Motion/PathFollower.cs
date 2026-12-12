#nullable enable
using System;

namespace LGame.Game.Entities.Motion
{
    /// <summary>路点数组的合并结果。</summary>
    public enum PathMergeKind
    {
        /// <summary>服务器下发空数组，路径被清除。</summary>
        Cleared,

        /// <summary>之前没有路径，按首次进入处理。</summary>
        FirstEntry,

        /// <summary>与当前路径相同或只是延长：只更新数组与 index 裁剪提示，当前段不动。</summary>
        SamePath,

        /// <summary>到达数组是当前路径的旧副本，丢弃数组。</summary>
        StaleDropped,

        /// <summary>判定为重规划：按当前位置投影选前方点接入。</summary>
        Replanned,

        /// <summary>新路径整体在身后，移动中接入会倒退：保持当前段，延后到段末安全点再接入。</summary>
        Deferred
    }

    /// <summary>不改变路径状态的合并预览，供控制器决定是否等 index 再应用。</summary>
    public enum PathMergePreview
    {
        Cleared,
        FirstEntry,
        Same,
        Suffix,
        Stale,
        Different
    }

    /// <summary>路径 index 的处理结果。</summary>
    public enum IndexApplyResult
    {
        /// <summary>index 前进，只更新裁剪提示，当前段保持。</summary>
        Applied,

        /// <summary>index 相同或落后，忽略。</summary>
        IgnoredSameOrBehind,

        /// <summary>index 越界，忽略。</summary>
        IgnoredOutOfRange,

        /// <summary>路径还没到，index 先缓存。</summary>
        CachedNoPath,

        /// <summary>延后重规划还没生效，index 先存给新路径，安全点接入时只作参考。</summary>
        CachedForReplan
    }

    /// <summary>一次路径推进的结果。</summary>
    public enum PathAdvanceResult
    {
        /// <summary>没有活动段，本 tick 不移动。</summary>
        NoSegment,

        /// <summary>仍在移动。</summary>
        Moved,

        /// <summary>路径在本 tick 走完。</summary>
        Completed
    }

    /// <summary>路径合并结果。RequiresPositionSnap 为 true 时调用方要先放置位置再调用 BeginAt。</summary>
    public readonly struct PathMergeResult
    {
        public PathMergeResult(PathMergeKind kind, int entryIndex, bool requiresPositionSnap, Vec3 snapPosition)
        {
            Kind = kind;
            EntryIndex = entryIndex;
            RequiresPositionSnap = requiresPositionSnap;
            SnapPosition = snapPosition;
        }

        public PathMergeKind Kind { get; }

        public int EntryIndex { get; }

        public bool RequiresPositionSnap { get; }

        public Vec3 SnapPosition { get; }
    }

    /// <summary>
    /// 路径跟随器：保存路点数组、当前段和段内进度，只推进路径，不操作 View、不写逻辑位置。
    /// 服务器路径不带 PathId/版本，同一路径靠数组前缀/后缀判断。新路径以服务器坐标 +
    /// points[index] 为当前段，用客户端当前位置投影选前方顶点。
    /// index 是服务器当前目标点（正在前往的点），index + 1 才是下一点；
    /// 首次进入落在服务器坐标后目标 points[index]，运行中同路径 index 只作裁剪提示。
    /// </summary>
    public sealed class PathFollower
    {
        private const float Epsilon = 1e-3f;

        private Vec3[] points = Array.Empty<Vec3>();
        private int serverIndex = -1;
        private int serverIndexOffset;
        private int cachedIndexBeforePath = -1;
        private int lastPathIndexHint = -1;
        private bool hasActiveSegment;
        private bool isBridgeSegment;
        private Vec3 position;
        private Vec3 segmentTarget;
        private int segmentTargetIndex = -1;
        private float segmentProgress;
        private int skippedVertexCount;
        private int segmentStartCount;
        private int interruptedSegmentCount;
        private int segmentCancelCount;
        private int replanSwitchCount;
        private int deferredReplanCount;
        private int deferredReplanAppliedCount;
        private bool hasDeferredReplan;
        private Vec3[] deferredPoints = Array.Empty<Vec3>();
        private int deferredIndexHint = -1;
        private string lastCancelReason = string.Empty;

        public bool HasPath => points.Length > 0;

        public bool HasActiveSegment => hasActiveSegment;

        public int PointCount => points.Length;

        /// <summary>当前生效的裁剪提示下标；-1 表示不裁剪（重规划与投影接入时不裁剪，避免跳过弯道）。</summary>
        public int ServerIndex => serverIndex;

        /// <summary>路径未到时缓存的 index；同一帧多个 index 只保留最后一个。</summary>
        public int CachedIndexBeforePath => cachedIndexBeforePath;

        /// <summary>最近一次数组携带的 index 原始值，仅作服务器进度参考。</summary>
        public int LastPathIndexHint => lastPathIndexHint;

        public int SegmentTargetIndex => segmentTargetIndex;

        public Vec3 SegmentTarget => segmentTarget;

        public float SegmentProgress => segmentProgress;

        public bool IsBridgeSegment => isBridgeSegment;

        /// <summary>路径模拟位置，只有 XZ 有效：服务器路点的 Y 不参与移动。</summary>
        public Vec3 Position => position;

        public int SkippedVertexCount => skippedVertexCount;

        public int SegmentStartCount => segmentStartCount;

        /// <summary>段未走完就被替换的次数。index 更新不应增加它。</summary>
        public int InterruptedSegmentCount => interruptedSegmentCount;

        /// <summary>显式取消（锁、技能、强同步、摇杆切换）的次数。</summary>
        public int SegmentCancelCount => segmentCancelCount;

        public int ReplanSwitchCount => replanSwitchCount;

        /// <summary>是否有因新路径整体在身后而延后到安全点接入的重规划。</summary>
        public bool HasDeferredReplan => hasDeferredReplan;

        /// <summary>重规划因整体在身后被延后的累计次数。</summary>
        public int DeferredReplanCount => deferredReplanCount;

        /// <summary>延后重规划在安全点实际接入的累计次数。</summary>
        public int DeferredReplanAppliedCount => deferredReplanAppliedCount;

        public string LastCancelReason => lastCancelReason;

        /// <summary>路径未到时缓存 index；路径到齐后由 ApplyPath 消费。</summary>
        public void CacheIndexBeforePath(int index) => cachedIndexBeforePath = index;

        /// <summary>
        /// 应用服务器 index。index 前进时只更新裁剪提示：不清空路径、不瞬移、不 kill 当前段。
        /// </summary>
        public IndexApplyResult ApplyServerIndex(int index)
        {
            if (points.Length == 0)
            {
                CacheIndexBeforePath(index);
                return IndexApplyResult.CachedNoPath;
            }

            if (hasDeferredReplan)
            {
                // index 属于还没生效的新路径，不能套到当前数组上裁剪。
                deferredIndexHint = index;
                return IndexApplyResult.CachedForReplan;
            }

            int mappedIndex = index + serverIndexOffset;
            if (mappedIndex < 0 || mappedIndex >= points.Length)
            {
                return IndexApplyResult.IgnoredOutOfRange;
            }

            if (mappedIndex <= serverIndex)
            {
                return IndexApplyResult.IgnoredSameOrBehind;
            }

            serverIndex = mappedIndex;
            return IndexApplyResult.Applied;
        }

        /// <summary>
        /// 合并一条新路点数组。同路径保持进行中的段；走完后收到尾部追加时继续行走。
        /// 首次进入：index 是当前目标点，客户端落在服务器坐标后朝 points[index] 走。
        /// 不同路径：以服务器坐标 + points[index] + points[index+1] 为权威方向，
        /// 用客户端当前位置在折线上投影，选前方最近顶点；没有前方入口时保持当前段，延后到安全点。
        /// </summary>
        public PathMergeResult ApplyPath(
            Vec3[] newPoints,
            int indexHint,
            Vec3 currentPosition,
            bool hasServerPosition,
            Vec3 serverPosition,
            bool allowSnapToIndex)
        {
            if (newPoints == null)
            {
                throw new ArgumentNullException(nameof(newPoints));
            }

            int suffixOffset = 0;
            PathMatch match = points.Length > 0 && newPoints.Length > 0
                ? Classify(newPoints, out suffixOffset)
                : PathMatch.Different;
            if (match == PathMatch.Stale)
            {
                return new PathMergeResult(PathMergeKind.StaleDropped, segmentTargetIndex, false, Vec3.Zero);
            }

            lastPathIndexHint = indexHint;
            cachedIndexBeforePath = -1;

            if (newPoints.Length == 0)
            {
                Clear("empty-path");
                return new PathMergeResult(PathMergeKind.Cleared, -1, false, Vec3.Zero);
            }

            bool hasIndex = indexHint >= 0 && indexHint < newPoints.Length;

            if (points.Length == 0)
            {
                serverIndexOffset = 0;

                if (allowSnapToIndex && hasServerPosition)
                {
                    // 首次 AOI：落在服务器坐标；index 是当前目标点，不是起点。
                    int targetIndex = hasIndex ? indexHint : 0;
                    points = newPoints;
                    serverIndex = targetIndex;
                    return new PathMergeResult(PathMergeKind.FirstEntry, targetIndex, true, serverPosition);
                }

                // 非首次或没有服务器坐标：保持当前位置，目标从 index 开始；不吸附。
                int entry;
                if (hasServerPosition && hasIndex)
                {
                    entry = SelectEntryOnServerPath(newPoints, indexHint, serverPosition, currentPosition, false, Vec3.Zero);
                }
                else
                {
                    entry = SelectForwardEntry(newPoints, hasIndex ? indexHint : 0, currentPosition, false, Vec3.Zero);
                }

                points = newPoints;
                serverIndex = -1;
                if (entry < 0)
                {
                    // 首次路径整体在身后：先存路径，不往后退；等下一个 index/强同步。
                    return new PathMergeResult(PathMergeKind.FirstEntry, -1, false, Vec3.Zero);
                }

                StartSegment(currentPosition, newPoints[entry], entry, true);
                return new PathMergeResult(PathMergeKind.FirstEntry, entry, false, Vec3.Zero);
            }

            if (match == PathMatch.Same || match == PathMatch.Suffix)
            {
                bool resumeFromTail = !hasActiveSegment && segmentTargetIndex == points.Length - 1
                    && match == PathMatch.Same && newPoints.Length > points.Length;
                // 同路径：尾部追加更新数组；服务器只发剩余后缀时保留现有数组和当前段，
                // 把服务器 index 按后缀偏移映射成当前数组的下标，只作裁剪提示。
                if (match == PathMatch.Same)
                {
                    points = newPoints;
                    serverIndexOffset = 0;
                }
                else
                {
                    // 保留当前数组；后续 index 消息都相对后缀数组，按偏移映射。
                    serverIndexOffset = suffixOffset;
                }

                ClearDeferredReplan();

                if (indexHint >= 0)
                {
                    ApplyServerIndex(indexHint);
                }

                if (resumeFromTail)
                {
                    position = currentPosition;
                    CompleteSegment();
                }

                return new PathMergeResult(PathMergeKind.SamePath, segmentTargetIndex, false, Vec3.Zero);
            }

            // 不同路径：优先用服务器当前段方向；没有服务器坐标时退回客户端当前移动方向。
            Vec3 direction = segmentTarget - currentPosition;
            bool hasDirection = hasActiveSegment && direction.LengthXZ > Epsilon;
            if (hasDirection)
            {
                direction = direction * (1f / direction.LengthXZ);
            }

            int replanEntry;
            if (hasServerPosition && hasIndex)
            {
                Vec3 serverDirection = newPoints[indexHint] - serverPosition;
                if (serverDirection.LengthXZ > Epsilon)
                {
                    direction = serverDirection * (1f / serverDirection.LengthXZ);
                    hasDirection = true;
                }

                replanEntry = SelectEntryOnServerPath(newPoints, indexHint, serverPosition, currentPosition, hasDirection, direction);
            }
            else
            {
                replanEntry = SelectForwardEntry(newPoints, hasIndex ? indexHint : 0, currentPosition, hasDirection, direction);
            }

            if (replanEntry < 0)
            {
                // 新路径整体在身后：移动中切过去会立刻倒退。保持当前段，
                // 到当前段末的安全点再按最近点接入，保留弯点。
                deferredPoints = newPoints;
                deferredIndexHint = indexHint;
                hasDeferredReplan = true;
                deferredReplanCount++;
                return new PathMergeResult(PathMergeKind.Deferred, -1, false, Vec3.Zero);
            }

            points = newPoints;
            serverIndex = -1;
            serverIndexOffset = 0;
            ClearDeferredReplan();
            if (hasActiveSegment)
            {
                replanSwitchCount++;
            }

            StartSegment(currentPosition, newPoints[replanEntry], replanEntry, true);
            return new PathMergeResult(PathMergeKind.Replanned, replanEntry, false, Vec3.Zero);
        }

        /// <summary>只读预览：不改变路径状态，用于控制器决定是否等 index 再应用。</summary>
        public PathMergePreview Preview(Vec3[] newPoints)
        {
            if (newPoints == null)
            {
                throw new ArgumentNullException(nameof(newPoints));
            }

            if (newPoints.Length == 0)
            {
                return PathMergePreview.Cleared;
            }

            if (points.Length == 0)
            {
                return PathMergePreview.FirstEntry;
            }

            PathMatch match = Classify(newPoints, out _);
            return match switch
            {
                PathMatch.Same => PathMergePreview.Same,
                PathMatch.Suffix => PathMergePreview.Suffix,
                PathMatch.Stale => PathMergePreview.Stale,
                _ => PathMergePreview.Different
            };
        }

        /// <summary>首次进入落位后调用：从 origin（服务器坐标）走向 points[targetIndex]。</summary>
        public void BeginAt(int targetIndex, Vec3 origin)
        {
            if (targetIndex < 0 || targetIndex >= points.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(targetIndex));
            }

            StartSegment(origin, points[targetIndex], targetIndex, true);
        }

        /// <summary>沿路径推进指定距离，不按队列长度加速。</summary>
        public PathAdvanceResult Advance(float distance)
        {
            if (!hasActiveSegment)
            {
                return PathAdvanceResult.NoSegment;
            }

            float remaining = distance;
            while (hasActiveSegment)
            {
                float toTarget = Vec3.DistanceXZ(position, segmentTarget);
                if (remaining < toTarget)
                {
                    position = MoveTowardsXZ(position, segmentTarget, remaining);
                    segmentProgress += remaining;
                    return PathAdvanceResult.Moved;
                }

                position = segmentTarget;
                segmentProgress += toTarget;
                remaining -= toTarget;
                hasActiveSegment = false;
                CompleteSegment();
            }

            return PathAdvanceResult.Completed;
        }

        /// <summary>取消路径（锁开始、技能释放、强同步、摇杆接管）。</summary>
        public void Clear(string reason)
        {
            if (hasActiveSegment)
            {
                segmentCancelCount++;
                lastCancelReason = reason;
            }

            hasActiveSegment = false;
            isBridgeSegment = false;
            points = Array.Empty<Vec3>();
            serverIndex = -1;
            serverIndexOffset = 0;
            cachedIndexBeforePath = -1;
            segmentTargetIndex = -1;
            segmentProgress = 0f;
            ClearDeferredReplan();
        }

        /// <summary>池化重置：清空全部路径状态，包括路径未到时缓存的 index。</summary>
        public void Reset()
        {
            Clear("reset");
            lastPathIndexHint = -1;
            skippedVertexCount = 0;
            segmentStartCount = 0;
            interruptedSegmentCount = 0;
            segmentCancelCount = 0;
            replanSwitchCount = 0;
            deferredReplanCount = 0;
            deferredReplanAppliedCount = 0;
            lastCancelReason = string.Empty;
            position = Vec3.Zero;
            segmentTarget = Vec3.Zero;
        }

        private void CompleteSegment()
        {
            if (hasDeferredReplan)
            {
                ApplyDeferredReplan();
                return;
            }

            int nextIndex = segmentTargetIndex + 1;

            // 裁剪已消费点：只在这里生效，所以当前段永远不会被 index 更新 kill。
            if (serverIndex > nextIndex)
            {
                int clamped = Math.Min(serverIndex, points.Length - 1);
                skippedVertexCount += clamped - nextIndex;
                nextIndex = clamped;
            }

            if (nextIndex >= points.Length)
            {
                return;
            }

            StartSegment(position, points[nextIndex], nextIndex, false);
        }

        /// <summary>
        /// 当前段在安全点结束后接入延后的重规划：此时没有移动方向约束，
        /// 按最近投影点接入，投影钳制在弯点时保留弯点，不跳过弯道。
        /// </summary>
        private void ApplyDeferredReplan()
        {
            Vec3[] newPoints = deferredPoints;
            int indexHint = deferredIndexHint;
            ClearDeferredReplan();

            if (newPoints.Length == 0)
            {
                return;
            }

            points = newPoints;
            serverIndex = -1;
            serverIndexOffset = 0;
            if (indexHint >= 0)
            {
                lastPathIndexHint = indexHint;
            }

            int entry = SelectForwardEntry(points, Math.Max(0, indexHint), position, false, Vec3.Zero);
            deferredReplanAppliedCount++;
            replanSwitchCount++;
            StartSegment(position, points[entry], entry, true);
        }

        private void ClearDeferredReplan()
        {
            hasDeferredReplan = false;
            deferredPoints = Array.Empty<Vec3>();
            deferredIndexHint = -1;
        }

        private void StartSegment(Vec3 origin, Vec3 target, int targetIndex, bool isBridge)
        {
            if (hasActiveSegment)
            {
                interruptedSegmentCount++;
            }

            hasActiveSegment = true;
            isBridgeSegment = isBridge;
            position = new Vec3(origin.X, 0f, origin.Z);
            segmentTarget = new Vec3(target.X, 0f, target.Z);
            segmentTargetIndex = targetIndex;
            segmentProgress = 0f;
            segmentStartCount++;
        }

        private PathMatch Classify(Vec3[] newPoints, out int suffixOffset)
        {
            suffixOffset = 0;

            if (newPoints.Length >= points.Length && IsPrefix(points, newPoints))
            {
                return PathMatch.Same;
            }

            if (newPoints.Length < points.Length)
            {
                if (IsPrefix(newPoints, points))
                {
                    // 新数组是当前路径的前缀：只有它的点都已被消费时才当作旧副本丢弃，
                    // 否则无法判断，按重规划处理（宁可在安全点切换，也不丢弃可能仍然有效的路径）。
                    int lastNewIndex = newPoints.Length - 1;
                    if (!hasActiveSegment || lastNewIndex <= segmentTargetIndex)
                    {
                        return PathMatch.Stale;
                    }
                }
                int offset = points.Length - newPoints.Length;
                if (IsPrefixAt(newPoints, points, offset))
                {
                    // 服务器裁掉已消费前缀，只发送剩余后缀：按同路径合并，避免误判重规划而切弯。
                    suffixOffset = offset;
                    return PathMatch.Suffix;
                }
            }

            return PathMatch.Different;
        }

        private static bool IsPrefix(Vec3[] prefix, Vec3[] array) => IsPrefixAt(prefix, array, 0);

        private static bool IsPrefixAt(Vec3[] prefix, Vec3[] array, int start)
        {
            for (int i = 0; i < prefix.Length; i++)
            {
                if (Vec3.DistanceXZ(prefix[i], array[start + i]) > Epsilon)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// 把当前位置投影到路径上，返回前方最近段的终点下标；入口点相对当前移动方向在身后时跳过。
        /// 投影钳制在弯点时返回该弯点（段终点），不会跳过弯道。没有活动方向时不做前方过滤。
        /// 没有可用入口时返回 -1，由调用方延后到安全点。
        /// </summary>
        private int SelectForwardEntry(Vec3[] path, int startIndex, Vec3 currentPosition, bool hasDirection, Vec3 direction)
        {
            int start = Math.Clamp(startIndex, 0, path.Length - 1);

            // 先把 start 点本身作为候选：它就是服务器当前的目标点。
            int bestEntry = -1;
            float bestDistance = float.MaxValue;
            if (!IsBehind(currentPosition, path[start], hasDirection, direction))
            {
                bestEntry = start;
                bestDistance = Vec3.DistanceXZ(currentPosition, path[start]);
            }

            for (int i = start; i < path.Length - 1; i++)
            {
                Vec3 to = path[i + 1];
                if (IsBehind(currentPosition, to, hasDirection, direction))
                {
                    continue;
                }

                Vec3 from = path[i];
                float t = ProjectParameter(currentPosition, from, to);
                Vec3 projected = Vec3.Lerp(from, to, t);
                float distance = Vec3.DistanceXZ(currentPosition, projected);
                if (distance < bestDistance - Epsilon)
                {
                    bestDistance = distance;
                    bestEntry = i + 1;
                }
            }

            return bestEntry;
        }

        /// <summary>
        /// 按服务器的当前段选入口：serverPosition → points[startIndex] 是当前段，
        /// 之后是 points[startIndex] → points[startIndex+1]……。取客户端位置投影最近、
        /// 且不位于移动方向身后的段终点。
        /// </summary>
        private int SelectEntryOnServerPath(
            Vec3[] path,
            int startIndex,
            Vec3 serverPosition,
            Vec3 currentPosition,
            bool hasDirection,
            Vec3 direction)
        {
            if (startIndex < 0 || startIndex >= path.Length)
            {
                return -1;
            }

            Vec3 target = path[startIndex];
            int bestEntry = -1;
            float bestDistance = float.MaxValue;

            if (!IsBehind(currentPosition, target, hasDirection, direction))
            {
                float t = ProjectParameter(currentPosition, serverPosition, target);
                Vec3 projected = Vec3.Lerp(serverPosition, target, t);
                bestDistance = Vec3.DistanceXZ(currentPosition, projected);
                bestEntry = startIndex;
            }

            for (int i = startIndex; i < path.Length - 1; i++)
            {
                Vec3 to = path[i + 1];
                if (IsBehind(currentPosition, to, hasDirection, direction))
                {
                    continue;
                }

                float t = ProjectParameter(currentPosition, path[i], to);
                Vec3 projected = Vec3.Lerp(path[i], to, t);
                float distance = Vec3.DistanceXZ(currentPosition, projected);
                if (distance < bestDistance - Epsilon)
                {
                    bestDistance = distance;
                    bestEntry = i + 1;
                }
            }

            return bestEntry;
        }

        private static bool IsBehind(Vec3 origin, Vec3 candidate, bool hasDirection, Vec3 direction)
        {
            if (!hasDirection)
            {
                return false;
            }

            float dot = (candidate.X - origin.X) * direction.X + (candidate.Z - origin.Z) * direction.Z;
            return dot < -Epsilon;
        }

        private static float ProjectParameter(Vec3 point, Vec3 from, Vec3 to)
        {
            float abx = to.X - from.X;
            float abz = to.Z - from.Z;
            float lengthSquared = abx * abx + abz * abz;
            if (lengthSquared <= Epsilon * Epsilon)
            {
                return 0f;
            }

            float t = ((point.X - from.X) * abx + (point.Z - from.Z) * abz) / lengthSquared;
            return Math.Clamp(t, 0f, 1f);
        }

        private static Vec3 MoveTowardsXZ(Vec3 from, Vec3 to, float distance)
        {
            float dx = to.X - from.X;
            float dz = to.Z - from.Z;
            float length = MathF.Sqrt(dx * dx + dz * dz);
            if (length <= 1e-6f)
            {
                return new Vec3(to.X, 0f, to.Z);
            }

            float t = distance / length;
            return new Vec3(from.X + dx * t, 0f, from.Z + dz * t);
        }

        private enum PathMatch
        {
            Same,
            Suffix,
            Stale,
            Different
        }
    }
}
