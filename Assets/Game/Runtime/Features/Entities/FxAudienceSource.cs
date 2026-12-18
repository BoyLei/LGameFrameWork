namespace LGame.Game.Entities
{
    /// <summary>旧入口兼容用身份输入；只在新 Play 时读取，没有身份变更通知。</summary>
    public sealed class FxAudienceSource
    {
        internal long? ViewerId { get; private set; }
        internal long? OwnerId { get; private set; }

        public void SetIdentities(long? viewerId, long? ownerId)
        {
            ViewerId = viewerId;
            OwnerId = ownerId;
        }
    }
}
