#nullable enable
using System;
using System.Collections.Generic;
using LGame.Game.Entities.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>仲裁事件记录器：订阅 MovementController，用于 trace 输出与场景断言。</summary>
    public sealed class MovementTraceRecorder : IMovementObserver
    {
        private readonly List<MovementEvent> events = new List<MovementEvent>();

        public IReadOnlyList<MovementEvent> Events => events;

        public void OnMovementEvent(MovementEvent movementEvent) => events.Add(movementEvent);

        public int CountOf(MovementEventKind kind)
        {
            int count = 0;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Kind == kind)
                {
                    count++;
                }
            }

            return count;
        }

        public int IndexOf(MovementEventKind kind) => IndexOf(kind, 0);

        /// <summary>从指定下标开始查找事件，用于断言同一阶段内的先后顺序。</summary>
        public int IndexOf(MovementEventKind kind, int startIndex)
        {
            for (int i = Math.Max(0, startIndex); i < events.Count; i++)
            {
                if (events[i].Kind == kind)
                {
                    return i;
                }
            }

            return -1;
        }

        public void Clear() => events.Clear();

        public IEnumerable<string> FormatLines()
        {
            for (int i = 0; i < events.Count; i++)
            {
                MovementEvent e = events[i];
                yield return $"    [tick {e.Tick}] {e.Kind} idx={e.Index} pos={e.Position} {e.Detail}";
            }
        }
    }
}
