using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace LGame.Game
{
    public enum AoiState { Outside, Preview, Inside }
    public enum AoiChannel { Entity, WorldFx }
    public enum AoiDistance { HorizontalXZ, SpatialXYZ }

    public readonly struct AoiHandle
    {
        internal readonly int Slot;
        internal readonly uint Generation;

        internal AoiHandle(int slot, uint generation)
        {
            Slot = slot;
            Generation = generation;
        }
    }

    public readonly struct AoiRegistration
    {
        public AoiHandle Handle { get; }
        public AoiState InitialState { get; }

        internal AoiRegistration(AoiHandle handle, AoiState initialState)
        {
            Handle = handle;
            InitialState = initialState;
        }
    }

    public readonly struct AoiChange
    {
        public AoiHandle Handle { get; }
        public AoiState Previous { get; }
        public AoiState Current { get; }
        internal ulong Batch { get; }

        internal AoiChange(AoiHandle handle, AoiState previous, AoiState current, ulong batch)
        {
            Handle = handle;
            Previous = previous;
            Current = current;
            Batch = batch;
        }
    }

    public readonly struct AoiRanges : IEquatable<AoiRanges>
    {
        public float InsideEnter { get; }
        public float InsideExit { get; }
        public float PreviewEnter { get; }
        public float PreviewExit { get; }

        public AoiRanges(float insideEnter, float insideExit, float previewEnter, float previewExit)
        {
            InsideEnter = insideEnter;
            InsideExit = insideExit;
            PreviewEnter = previewEnter;
            PreviewExit = previewExit;
            Validate();
        }

        internal void Validate()
        {
            if (!(InsideEnter > 0f && InsideEnter <= InsideExit && InsideExit < PreviewEnter
                && PreviewEnter <= PreviewExit && PreviewExit < float.PositiveInfinity))
                throw new ArgumentException("Expected 0 < insideEnter <= insideExit < previewEnter <= previewExit, all finite.");
        }

        public bool Equals(AoiRanges other) => InsideEnter == other.InsideEnter
            && InsideExit == other.InsideExit && PreviewEnter == other.PreviewEnter && PreviewExit == other.PreviewExit;

        public override bool Equals(object obj) => obj is AoiRanges other && Equals(other);
        public override int GetHashCode() => (InsideEnter, InsideExit, PreviewEnter, PreviewExit).GetHashCode();
    }

    /// <summary>Main-thread classifier. One manager per session/map context.</summary>
    public sealed class AoiManager
    {
        private struct Entry
        {
            internal Vector3 Position;
            internal AoiState State;
            internal AoiChannel Channel;
            internal uint Generation;
            internal bool Active;
            internal bool Dirty;
            internal bool Committed;
            internal int ActiveIndex;
        }

        private static long lastGeneration;

        private readonly List<Entry> entries;
        private readonly Stack<int> free;
        private readonly List<int> active;
        private readonly List<AoiHandle> dirty;
        private readonly List<AoiChange> entityChanges;
        private readonly List<AoiChange> worldFxChanges;
        private readonly AoiDistance metric;
        private Vector3 center;
        private AoiRanges ranges;
        private bool hasEvaluated;
        private ulong batch;

        public AoiManager(Vector3 center, AoiRanges ranges, AoiDistance metric, int capacity = 0)
        {
            CheckPosition(center);
            ranges.Validate();
            if (metric != AoiDistance.HorizontalXZ && metric != AoiDistance.SpatialXYZ)
                throw new ArgumentOutOfRangeException(nameof(metric));

            this.center = center;
            this.ranges = ranges;
            this.metric = metric;
            entries = new List<Entry>(capacity);
            free = new Stack<int>(capacity);
            active = new List<int>(capacity);
            dirty = new List<AoiHandle>(capacity);
            entityChanges = new List<AoiChange>(capacity);
            worldFxChanges = new List<AoiChange>();
        }

        public AoiRegistration Register(AoiChannel channel, Vector3 position)
        {
            CheckPosition(position);
            ChangesFor(channel);
            uint generation = NextGeneration();
            int slot = free.Count != 0 ? free.Pop() : entries.Count;
            var entry = new Entry
            {
                Active = true,
                Dirty = true,
                ActiveIndex = active.Count,
                Generation = generation,
                Channel = channel,
                Position = position,
                State = Classify(position, AoiState.Outside)
            };
            if (slot == entries.Count)
                entries.Add(entry);
            else
                entries[slot] = entry;

            active.Add(slot);
            var handle = new AoiHandle(slot, entry.Generation);
            dirty.Add(handle);
            return new AoiRegistration(handle, entry.State);
        }

        public bool UpdatePosition(AoiHandle handle, Vector3 position)
        {
            if (!IsAlive(handle))
                return false;

            CheckPosition(position);
            Entry entry = entries[handle.Slot];
            if (entry.Position.Equals(position))
                return true;

            entry.Position = position;
            if (!entry.Dirty)
            {
                dirty.Add(handle);
                entry.Dirty = true;
            }
            entries[handle.Slot] = entry;
            return true;
        }

        public bool Unregister(AoiHandle handle)
        {
            if (!IsAlive(handle))
                return false;

            int index = entries[handle.Slot].ActiveIndex;
            int last = active.Count - 1;
            if (index != last)
            {
                int movedSlot = active[last];
                active[index] = movedSlot;
                Entry moved = entries[movedSlot];
                moved.ActiveIndex = index;
                entries[movedSlot] = moved;
            }
            active.RemoveAt(last);
            entries[handle.Slot] = new Entry { Generation = handle.Generation };
            free.Push(handle.Slot);
            return true;
        }

        public bool IsAlive(AoiHandle handle) => handle.Generation != 0
            && (uint)handle.Slot < (uint)entries.Count && entries[handle.Slot].Active
            && entries[handle.Slot].Generation == handle.Generation;

        public bool TryGetState(AoiHandle handle, out AoiState state)
        {
            bool alive = IsAlive(handle);
            state = alive ? entries[handle.Slot].State : AoiState.Outside;
            return alive;
        }

        public bool IsCurrent(AoiChange change) => hasEvaluated && change.Batch == batch
            && TryGetState(change.Handle, out AoiState state) && state == change.Current;

        /// <summary>Call after logical updates; consume the result before the next evaluation.</summary>
        public void Evaluate(Vector3 observer, AoiRanges configuration, bool invalidateAll = false)
        {
            CheckPosition(observer);
            configuration.Validate();
            bool full = invalidateAll || !hasEvaluated || !center.Equals(observer) || !ranges.Equals(configuration);
            center = observer;
            ranges = configuration;
            hasEvaluated = true;
            batch++;
            entityChanges.Clear();
            worldFxChanges.Clear();

            if (full)
            {
                foreach (int slot in active)
                    Reclassify(slot);
            }
            else
            {
                foreach (AoiHandle handle in dirty)
                    if (IsAlive(handle))
                        Reclassify(handle.Slot);
            }
            dirty.Clear();
        }

        /// <summary>Copies immutable records into a caller-owned reusable buffer.</summary>
        public void CollectChanges(AoiChannel channel, List<AoiChange> destination)
        {
            if (destination == null)
                throw new ArgumentNullException(nameof(destination));

            List<AoiChange> source = ChangesFor(channel);
            destination.Clear();
            destination.AddRange(source);
        }

        private void Reclassify(int slot)
        {
            Entry entry = entries[slot];
            AoiState next = Classify(entry.Position, entry.Committed ? entry.State : AoiState.Outside);
            if (entry.State != next)
            {
                var handle = new AoiHandle(slot, entry.Generation);
                ChangesFor(entry.Channel).Add(new AoiChange(handle, entry.State, next, batch));
            }
            entry.State = next;
            entry.Dirty = false;
            entry.Committed = true;
            entries[slot] = entry;
        }

        private AoiState Classify(Vector3 position, AoiState previous)
        {
            double x = (double)position.x - center.x;
            double y = metric == AoiDistance.SpatialXYZ ? (double)position.y - center.y : 0d;
            double z = (double)position.z - center.z;
            double distanceSquared = x * x + y * y + z * z;
            double inner = previous == AoiState.Inside ? ranges.InsideExit : ranges.InsideEnter;
            if (distanceSquared <= inner * inner)
                return AoiState.Inside;

            double outer = previous == AoiState.Outside ? ranges.PreviewEnter : ranges.PreviewExit;
            return distanceSquared <= outer * outer ? AoiState.Preview : AoiState.Outside;
        }

        private List<AoiChange> ChangesFor(AoiChannel channel)
        {
            switch (channel)
            {
                case AoiChannel.Entity: return entityChanges;
                case AoiChannel.WorldFx: return worldFxChanges;
                default: throw new ArgumentOutOfRangeException(nameof(channel));
            }
        }

        private static uint NextGeneration()
        {
            long prior;
            long next;
            do
            {
                prior = Interlocked.Read(ref lastGeneration);
                if (prior >= uint.MaxValue)
                    throw new InvalidOperationException("AOI registration identity space is exhausted.");
                next = prior + 1;
            } while (Interlocked.CompareExchange(ref lastGeneration, next, prior) != prior);

            return (uint)next;
        }

        private static void CheckPosition(Vector3 position)
        {
            if (!(Math.Abs(position.x) <= float.MaxValue && Math.Abs(position.y) <= float.MaxValue
                && Math.Abs(position.z) <= float.MaxValue))
                throw new ArgumentOutOfRangeException(nameof(position));
        }
    }
}
