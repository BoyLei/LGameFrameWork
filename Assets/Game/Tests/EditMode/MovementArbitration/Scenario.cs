#nullable enable

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>一个自测场景的运行上下文：断言集合与事件记录器。</summary>
    public sealed class ScenarioContext
    {
        public CheckList Checks { get; } = new CheckList();

        public MovementTraceRecorder Trace { get; } = new MovementTraceRecorder();
    }

    /// <summary>自测场景基类。场景直接驱动原型，不通过任何测试专用生产接口。</summary>
    public abstract class Scenario
    {
        public abstract string Name { get; }

        /// <summary>对应 BRIEF 或设计文档的验收要求。</summary>
        public abstract string Requirement { get; }

        public abstract void Run(ScenarioContext context);
    }
}
