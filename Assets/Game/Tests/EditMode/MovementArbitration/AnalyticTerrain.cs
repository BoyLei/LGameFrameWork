#nullable enable
using System;
using LGame.Game.Entities.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// 确定性解析地形，用于验证「Y 由地形决定」：高度随 XZ 变化，
    /// 因此任何手写 Y 或沿用服务器 Y 的实现都会在断言中暴露。
    /// </summary>
    public sealed class AnalyticTerrain : ITerrainHeightProvider
    {
        private readonly float baseHeight;
        private readonly float amplitude;
        private readonly float frequency;
        private readonly float slope;

        public AnalyticTerrain(float baseHeight = 10f, float amplitude = 2f, float frequency = 0.25f, float slope = 0.1f)
        {
            this.baseHeight = baseHeight;
            this.amplitude = amplitude;
            this.frequency = frequency;
            this.slope = slope;
        }

        public float SampleHeight(float x, float z) =>
            baseHeight + amplitude * MathF.Sin(x * frequency) + slope * z;
    }
}
