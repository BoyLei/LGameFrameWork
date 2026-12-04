using System;

namespace LGame.Game.Settings
{
    /// <summary>保存和校验当前应用会话选择的全局品质档位。</summary>
    public static class GameQualitySettings
    {
        private static GameQualityLevel qualityLevel = GameQualityLevel.Medium;

        public static GameQualityLevel GetQualityLevel() => qualityLevel;

        /// <summary>更新全局品质。已启动的 ResourceManager 保留启动时使用的配置。</summary>
        public static void SetQualityLevel(GameQualityLevel level)
        {
            if (level != GameQualityLevel.Low && level != GameQualityLevel.Medium && level != GameQualityLevel.High)
            {
                throw new ArgumentOutOfRangeException(nameof(level));
            }

            qualityLevel = level;
        }
    }
}
