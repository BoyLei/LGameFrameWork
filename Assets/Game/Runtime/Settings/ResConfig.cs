// 由 Tools/generate_resource_config.py 根据 Config/ResourceQuality.json 生成。
// 来源 https://github.com/BoyLei/LGameFrameWork
using System;
using AddressableResources;

namespace LGame.Game.Settings
{
    /// <summary>按品质档位提供启动所需的资源及对象池参数。</summary>
    public static class ResConfig
    {
        /// <summary>读取指定档位的资源配置，非法档位会被拒绝。</summary>
        public static ResourceConfiguration Get(GameQualityLevel level)
        {
            switch (level)
            {
                case GameQualityLevel.Low:
                    return new ResourceConfiguration(
                        prefabIdleSeconds: 30.0f,
                        assetIdleSeconds: 0.0f,
                        defaultPoolInstanceIdleSeconds: 60.0f,
                        defaultPoolCapacity: 16,
                        scanBudget: 64,
                        destroyBudget: 8,
                        entryBudget: 16);
                case GameQualityLevel.Medium:
                    return new ResourceConfiguration(
                        prefabIdleSeconds: 30.0f,
                        assetIdleSeconds: 0.0f,
                        defaultPoolInstanceIdleSeconds: 60.0f,
                        defaultPoolCapacity: 16,
                        scanBudget: 64,
                        destroyBudget: 8,
                        entryBudget: 16);
                case GameQualityLevel.High:
                    return new ResourceConfiguration(
                        prefabIdleSeconds: 30.0f,
                        assetIdleSeconds: 0.0f,
                        defaultPoolInstanceIdleSeconds: 60.0f,
                        defaultPoolCapacity: 16,
                        scanBudget: 64,
                        destroyBudget: 8,
                        entryBudget: 16);
                default:
                    throw new ArgumentOutOfRangeException(nameof(level));
            }
        }
    }
}
