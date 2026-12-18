namespace LGame.Game.Entities
{
    /// <summary>按全局状态统一调度实体主表现的创建、显示、层级和释放。</summary>
    /// <remarks>
    /// 仅限 Unity 主线程使用。当前为职责骨架，尚未接入 AppMain、EntitySession 或 AOI 消息。
    /// 后续集中处理：调度优先级与依赖、同帧加载上限、可见性与距离输入、
    /// 多实体 View 并存时的加载顺序，以及资源失败后的保底策略。
    /// 具体 View 的加载和释放仍由 EntitySession 完成，本类不直接持有资源凭证。
    /// </remarks>
    public sealed class EntityViewScheduler
    {
    }
}
