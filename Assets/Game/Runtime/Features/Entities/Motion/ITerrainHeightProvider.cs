#nullable enable
namespace LGame.Game.Entities.Motion
{
    /// <summary>
    /// 地形高度来源。逻辑位置与视觉位置的 Y 只能来自这里，
    /// 服务器坐标与技能坐标的 Y 不可信，客户端不手写 Y。
    /// </summary>
    public interface ITerrainHeightProvider
    {
        float SampleHeight(float x, float z);
    }
}
