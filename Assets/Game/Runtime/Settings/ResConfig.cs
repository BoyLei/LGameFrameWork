// 由 Tools/generate_resource_config.py 生成，默认源为 Assets/Game/Config/ResourceQuality.json。
// 来源 https://github.com/BoyLei/LGameFrameWork
using System;
using AddressableResources;

namespace LGame.Game.Settings
{
    /// <summary>按品质档位提供启动所需的资源及对象池参数。</summary>
    public static class ResConfig
    {
        private static readonly ResourceConfiguration low = new ResourceConfiguration(
            prefabIdleSeconds: 30.0f,
            assetIdleSeconds: 0.0f,
            defaultPoolInstanceIdleSeconds: 60.0f,
            defaultPoolCapacity: 16,
            scanBudget: 64,
            destroyBudget: 8,
            entryBudget: 16);

        private static readonly ResourceConfiguration medium = new ResourceConfiguration(
            prefabIdleSeconds: 30.0f,
            assetIdleSeconds: 0.0f,
            defaultPoolInstanceIdleSeconds: 60.0f,
            defaultPoolCapacity: 16,
            scanBudget: 64,
            destroyBudget: 8,
            entryBudget: 16);

        private static readonly ResourceConfiguration high = new ResourceConfiguration(
            prefabIdleSeconds: 30.0f,
            assetIdleSeconds: 0.0f,
            defaultPoolInstanceIdleSeconds: 60.0f,
            defaultPoolCapacity: 16,
            scanBudget: 64,
            destroyBudget: 8,
            entryBudget: 16);

        /// <summary>返回指定档位共享的只读资源配置，非法档位会被拒绝。</summary>
        public static ResourceConfiguration Get(GameQualityLevel level)
        {
            switch (level)
            {
                case GameQualityLevel.Low:
                    return low;
                case GameQualityLevel.Medium:
                    return medium;
                case GameQualityLevel.High:
                    return high;
                default:
                    throw new ArgumentOutOfRangeException(nameof(level));
            }
        }
    }
}
