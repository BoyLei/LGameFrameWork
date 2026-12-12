#nullable enable
using System.Collections.Generic;
using LGame.Game.Entities.Motion;

namespace LGame.Game.Bullets
{
    /// <summary>
    /// 子弹注册表：按 RuntimeId 路由服务器消息。已销毁或未知的 RuntimeId 一律拒绝，
    /// 避免迟到消息让子弹复活或错位。
    /// </summary>
    public sealed class BulletRegistry
    {
        private readonly Dictionary<int, BulletRuntime> bullets = new Dictionary<int, BulletRuntime>();
        private readonly HashSet<int> destroyedIds = new HashSet<int>();

        public bool TrySpawn(int runtimeId, Vec3 position, float time, Vec3 predictedTarget, float logicSpeed, out BulletRuntime bullet)
        {
            bullet = null!;
            if (destroyedIds.Contains(runtimeId) || bullets.ContainsKey(runtimeId))
            {
                return false;
            }

            bullet = new BulletRuntime(runtimeId, position, time, predictedTarget, logicSpeed);
            bullets.Add(runtimeId, bullet);
            return true;
        }

        public bool TryRoutePosition(int runtimeId, Vec3 position, float time)
        {
            return bullets.TryGetValue(runtimeId, out BulletRuntime? bullet) && bullet.OnPositionSample(position, time);
        }

        public bool TryRouteDestroy(int runtimeId, float time)
        {
            if (!bullets.TryGetValue(runtimeId, out BulletRuntime? bullet))
            {
                return false;
            }

            bool accepted = bullet.OnDestroy(time);
            if (accepted)
            {
                destroyedIds.Add(runtimeId);
                bullets.Remove(runtimeId);
            }

            return accepted;
        }

        public bool TryGet(int runtimeId, out BulletRuntime bullet) => bullets.TryGetValue(runtimeId, out bullet!);
    }
}
