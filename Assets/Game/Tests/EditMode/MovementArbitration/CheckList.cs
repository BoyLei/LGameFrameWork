#nullable enable
using System;
using System.Collections.Generic;
using LGame.Game.Entities.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>场景断言集合。断言失败只记录描述，不抛异常，保证一个场景能报出全部问题。</summary>
    public sealed class CheckList
    {
        private readonly List<string> failures = new List<string>();
        private readonly List<string> notes = new List<string>();

        public bool Passed => failures.Count == 0;

        public IReadOnlyList<string> Failures => failures;

        public IReadOnlyList<string> Notes => notes;

        public void True(bool condition, string description)
        {
            if (!condition)
            {
                failures.Add(description);
            }
        }

        public void False(bool condition, string description) => True(!condition, description);

        public void Near(float expected, float actual, float tolerance, string description)
        {
            if (!(MathF.Abs(expected - actual) <= tolerance))
            {
                failures.Add($"{description}（期望 {expected:F4}±{tolerance}，实际 {actual:F4}）");
            }
        }

        public void NearXZ(Vec3 expected, Vec3 actual, float tolerance, string description)
        {
            float distance = Vec3.DistanceXZ(expected, actual);
            if (!(distance <= tolerance))
            {
                failures.Add($"{description}（期望 XZ {expected}，实际 {actual}，距离 {distance:F4}）");
            }
        }

        public void Equal<T>(T expected, T actual, string description)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                failures.Add($"{description}（期望 {expected}，实际 {actual}）");
            }
        }

        public void Note(string text) => notes.Add(text);
    }
}
