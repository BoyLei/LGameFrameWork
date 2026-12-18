using System;
using AddressableResources;

namespace LGame.Game.Views
{
    /// <summary>将未激活的资源借用转换为 FX 独有的归还凭据。</summary>
    internal sealed class AddressableFxResourceLoader : IFxResourceLoader
    {
        private readonly ResourceManager resources;

        internal AddressableFxResourceLoader(ResourceManager resources)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
        }

        public Action Borrow(string address, Action<FxResourceLease> onDelivered)
        {
            RequestHandle request = resources.SpawnInactive(address, result =>
            {
                if (!result.Success)
                {
                    onDelivered(null);
                    return;
                }

                SpawnedInstance instance = result.Value;
                var lease = new FxResourceLease(instance.GameObject, () => resources.Recycle(instance));
                try
                {
                    onDelivered(lease);
                }
                catch
                {
                    lease.Dispose();
                    throw;
                }
            });
            return request.IsDone ? null : request.Cancel;
        }
    }
}
