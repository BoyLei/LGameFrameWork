using System;
using System.Collections.Generic;
using LGame.Game.Entities;
using UnityEngine;
using WorldSpatial.V1.Contracts;
using WorldSpatial.V1.Integration.PublicFacade;
using WorldSpatial.V1.Integration.StaticIngress;

namespace LGame.Game
{
    /// <summary>
    /// 由显式启用 C2 的逻辑会话持有的唯一空间写入桥。
    /// 不拥有游戏实体、不创建表现；空间句柄与业务 ID 只在真实提交后建立公开映射。
    /// </summary>
    public sealed partial class C2SpatialSession
    {
        private readonly StaticHostContext context;
        private readonly PublicAoiWorld world;
        private readonly AoiSession session;
        private readonly Dictionary<long, EntityHandle> committed = new();
        private readonly Dictionary<EntityHandle, long> committedIds = new();
        private readonly Dictionary<EntityHandle, long> retiredIds = new();
        // 默认句柄为同批注销；仅记录实际受理的变更，不复制全场实体。
        private Dictionary<long, EntityHandle> candidates = new();
        private Dictionary<EntityHandle, long> reservations = new();
        private Dictionary<long, EntityHandle> nextCandidates = new();
        private Dictionary<EntityHandle, long> nextReservations = new();
        private bool isAdvancing;
        private bool isDisposed;
        private bool readingStaticPackage;

        internal C2SpatialSession(AoiSession session, StaticHostContext context)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            world = context.World;
        }

        public long InstanceId => session.InstanceId;
        public AoiSession BusinessSession => session;
        public WorldSession Owner => context.Owner;
        public long PublishedVersion => world.PublishedVersion;
        public long NowTick => world.NowTick;
        public long TicksPerSecond => world.TicksPerSecond;
        internal int PendingStagedCount => world.PendingStagedCount;
        internal bool IsClosed => isDisposed;
        internal bool CanClose => !isAdvancing && !readingStaticPackage;
        internal event Action<C2SpatialSession> Closing;
        internal C2SpatialTickReceipt LastAdvance { get; private set; }

        // 仅可信的 C 层负责注册观察者、读与收集两路通知；其原始回调禁止调业务。
        internal IAoiWorld DynamicWorld => world;
        internal IAoiStaticQueries StaticWorld => world;

        /// <summary>业务实体已由原会话成功创建后，显式登记本次活动身份和真实冷体型。</summary>
        /// <remarks>登记受理不等于已发布；失败不释放原业务实体，不影响同批其它受理写。</remarks>
        public bool TryRegisterEntity(long entityId, ShapeConfig shape, out EntityHandle handle)
        {
            EnsureOpen();
            handle = default;
            if (readingStaticPackage || entityId == 0 ||
                EffectiveHandle(entityId) != default ||
                !session.TryGet(entityId, out Entity entity))
            {
                return false;
            }

            handle = world.Create(entityId, ToPosition(entity.Position), shape);
            if (handle == default)
            {
                return false;
            }

            ChangeBook[entityId] = handle;
            ReservationBook.Add(handle, entityId);
            return true;
        }

        /// <summary>注销本次完整空间身份，不调用业务死亡、回收或表现释放。</summary>
        public WriteStatus UnregisterEntity(EntityHandle handle)
        {
            EnsureOpen();
            if (readingStaticPackage)
            {
                return WriteStatus.Conflict;
            }
            if (!TryResolveWritable(handle, out long entityId))
            {
                return WriteStatus.InvalidHandle;
            }

            WriteStatus status = world.Remove(handle);
            if (status == WriteStatus.Queued)
            {
                ChangeBook[entityId] = default;
            }
            return status;
        }

        /// <summary>只由真实客户端位置生产者推送变化；不推动游戏实体、不伪造连续计划。</summary>
        public WriteStatus SetPosition(EntityHandle handle, Vector3 position)
        {
            EnsureOpen();
            if (readingStaticPackage)
            {
                return WriteStatus.Conflict;
            }
            return TryResolveWritable(handle, out _) ? world.SetPosition(handle, ToPosition(position)) :
                WriteStatus.InvalidHandle;
        }

        /// <summary>实际体型变化时独立提交，不经普通位置写入重建冷数据。</summary>
        public WriteStatus SetShape(EntityHandle handle, ShapeConfig shape)
        {
            EnsureOpen();
            if (readingStaticPackage)
            {
                return WriteStatus.Conflict;
            }
            return TryResolveWritable(handle, out _) ? world.SetShape(handle, shape) : WriteStatus.InvalidHandle;
        }

        /// <summary>实际朝向变化时独立提交刚体朝向。</summary>
        public WriteStatus SetOrientation(EntityHandle handle, Quaternion rotation)
        {
            EnsureOpen();
            if (readingStaticPackage)
            {
                return WriteStatus.Conflict;
            }
            return TryResolveWritable(handle, out _) ?
                world.SetOrientation(handle, new Rotation(rotation.x, rotation.y, rotation.z, rotation.w)) :
                WriteStatus.InvalidHandle;
        }

        /// <summary>瞬移、强同步或计划作废时先撤销可信计划，再由调用方写真实客户端位置。</summary>
        public WriteStatus InvalidateMotion(EntityHandle handle)
        {
            EnsureOpen();
            if (readingStaticPackage)
            {
                return WriteStatus.Conflict;
            }
            return TryResolveWritable(handle, out _) ? world.InvalidateMotion(handle) : WriteStatus.InvalidHandle;
        }

        /// <summary>只读取前次成功提交的完整稳定身份，不暴露预留句柄。</summary>
        public bool TryFindEntity(long entityId, out EntityHandle handle)
        {
            EnsureOpen();
            return committed.TryGetValue(entityId, out handle);
        }

        /// <summary>获取已发布句柄对应业务 ID；仅 C 的本批通知可同时查询刚退役的身份。</summary>
        internal bool TryGetNotificationEntityId(EntityHandle handle, out long entityId)
        {
            EnsureOpen();
            return committedIds.TryGetValue(handle, out entityId) ||
                retiredIds.TryGetValue(handle, out entityId);
        }

        /// <summary>将真实单次推进结果交给 C；即使回调异常也先核对已实际发布的身份。</summary>
        /// <remarks>原始核心回调只收集数据，业务通知必须在 Advance 返回并确认映射之后派发。</remarks>
        internal C2SpatialTickReceipt Advance(long nowTick)
        {
            EnsureOpen();
            if (isAdvancing || readingStaticPackage)
            {
                return new C2SpatialTickReceipt(TickStatus.Reentrant, true, false, world.NowTick,
                    world.PublishedVersion, world.PendingStagedCount);
            }

            long beforeTick = world.NowTick;
            long beforeVersion = world.PublishedVersion;
            long beforeStaticVersion = world.StaticVersion;
            int beforePending = world.PendingStagedCount;
            TickStatus status = TickStatus.Unchanged;
            isAdvancing = true;
            try
            {
                status = world.Tick(nowTick);
            }
            finally
            {
                isAdvancing = false;
                bool advanced = world.NowTick > beforeTick ||
                    world.PublishedVersion != beforeVersion || world.StaticVersion != beforeStaticVersion;
                // 重复同刻/倒退/重入的真实待提交数量不消费。不可仅以 Unchanged 推断。
                bool retained = status == TickStatus.Backwards || status == TickStatus.Reentrant ||
                    (!advanced && world.PendingStagedCount == beforePending);
                if (!retained)
                {
                    ConfirmBatch(advanced);
                }
                else if (nextCandidates.Count != 0 || HasNextSceneChanges)
                {
                    throw new InvalidOperationException("未消费的核心批次不得收到下一批提交写入。");
                }
                LastAdvance = new C2SpatialTickReceipt(status, retained, advanced, world.NowTick,
                    world.PublishedVersion, world.PendingStagedCount);
            }
            return LastAdvance;
        }

        /// <summary>明确放弃未提交批，保留已发布身份；回调中仅丢弃下一批。</summary>
        public void AbortPending()
        {
            EnsureOpen();
            if (readingStaticPackage)
            {
                throw new InvalidOperationException("静态输入读取中不能撤批。");
            }
            world.AbortPending();
            ChangeBook.Clear();
            ReservationBook.Clear();
            AbortSceneChanges();
        }

        /// <summary>由 C 在本次同步通知交付完全结束后释放刚退役映射。</summary>
        internal void FinishDelivery()
        {
            EnsureOpen();
            retiredIds.Clear();
            FinishStaticDelivery();
        }

        /// <summary>只释放空间世界及本桥账本；调用方依原会话生命周期释放业务实体。</summary>
        internal void Close()
        {
            if (isDisposed)
            {
                return;
            }
            if (isAdvancing || readingStaticPackage)
            {
                throw new InvalidOperationException("请在已结束的空间提交与输入读取之外关闭会话。");
            }

            isDisposed = true;
            try
            {
                // C 层在核心仍可访问时解绑动静两流，不能把资源释放归给核心。
                Closing?.Invoke(this);
            }
            finally
            {
                Closing = null;
                try
                {
                    world.Dispose();
                }
                finally
                {
                    committed.Clear();
                    committedIds.Clear();
                    retiredIds.Clear();
                    candidates.Clear();
                    reservations.Clear();
                    nextCandidates.Clear();
                    nextReservations.Clear();
                    DisposeSceneChanges();
                }
            }
        }

        private Dictionary<long, EntityHandle> ChangeBook => isAdvancing ? nextCandidates : candidates;
        private Dictionary<EntityHandle, long> ReservationBook => isAdvancing ? nextReservations : reservations;

        private EntityHandle EffectiveHandle(long entityId)
        {
            if (isAdvancing && nextCandidates.TryGetValue(entityId, out EntityHandle next))
            {
                return next;
            }
            return candidates.TryGetValue(entityId, out EntityHandle candidate) ? candidate :
                committed.TryGetValue(entityId, out EntityHandle current) ? current : default;
        }

        private bool TryResolveWritable(EntityHandle handle, out long entityId)
        {
            entityId = default;
            if (handle == default ||
                !(nextReservations.TryGetValue(handle, out entityId) ||
                  reservations.TryGetValue(handle, out entityId) ||
                  committedIds.TryGetValue(handle, out entityId)))
            {
                return false;
            }
            return EffectiveHandle(entityId) == handle;
        }

        private void ConfirmBatch(bool advanced)
        {
            retiredIds.Clear();
            foreach (KeyValuePair<long, EntityHandle> pair in candidates)
            {
                long entityId = pair.Key;
                committed.TryGetValue(entityId, out EntityHandle old);
                if (!world.TryFindById(entityId, out EntityHandle actual))
                {
                    actual = default;
                }
                // 只承认真实发布的当前完整身份。中段撤销时实际值仍为原柄。
                if (actual != default && actual != old && actual != pair.Value)
                {
                    throw new InvalidOperationException("核心已发布了桥账本之外的实体身份。");
                }
                if (old != default && old != actual)
                {
                    committedIds.Remove(old);
                    retiredIds.Add(old, entityId);
                    committed.Remove(entityId);
                }
                if (actual != default && actual != old)
                {
                    committed.Add(entityId, actual);
                    committedIds.Add(actual, entityId);
                }
            }
            ConfirmSceneChanges(advanced);

            candidates.Clear();
            reservations.Clear();
            (candidates, nextCandidates) = (nextCandidates, candidates);
            (reservations, nextReservations) = (nextReservations, reservations);
        }

        private void EnsureOpen()
        {
            if (isDisposed)
            {
                throw new ObjectDisposedException(nameof(C2SpatialSession));
            }
        }

        private static Position ToPosition(Vector3 value) => new Position(value.x, value.y, value.z);
    }
}
