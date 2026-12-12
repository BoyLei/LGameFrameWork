#nullable enable
namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// 场景循环保护：所有按条件推进的循环都必须带它，
    /// 避免规则被破坏时场景静默死循环而不是报 FAIL。
    /// </summary>
    public static class ScenarioLoop
    {
        public const int MaxIterations = 20000;

        public static bool ShouldContinue(int iteration, CheckList checks, string description)
        {
            if (iteration <= MaxIterations)
            {
                return true;
            }

            checks.True(false, $"{description}：迭代超过 {MaxIterations} 次仍未结束，疑似死循环");
            return false;
        }
    }
}
