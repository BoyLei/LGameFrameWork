namespace LGame.Game.Views
{
    /// <summary>
    /// 表示一次 View 资源使用的生命周期凭证。
    /// </summary>
    /// <remarks>
    /// 由具体资源适配方实现，负责取消尚未交付的请求或按后端协议归还已交付结果。
    /// 凭证登记到 <see cref="ViewFactory"/> 后，最终结束责任归工厂；实现必须保证重复结束不会重复归还。
    /// </remarks>
    public interface IViewResource
    {
        /// <summary>结束本次资源使用；重复调用不重复释放。</summary>
        void Release();
    }
}
