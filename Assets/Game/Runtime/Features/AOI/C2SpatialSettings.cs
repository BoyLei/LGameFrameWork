using WorldSpatial.V1.Ports;

namespace LGame.Game
{
    /// <summary>逻辑世界一次性空间、时基与容量配置；普通工厂始终关闭预测。</summary>
    public readonly struct C2SpatialSettings
    {
        public double CellWidth { get; }
        public double SafetyMargin { get; }
        public IndexLayer Layer { get; }
        public long TicksPerSecond { get; }
        public long PredictionLimitTicks { get; }
        public int Capacity { get; }
        public int FishSpokes { get; }
        public int FineCellLimit { get; }
        public int CoarseCellLimit { get; }
        public int CoarseRatio { get; }
        public long StartTick { get; }
        public long VisibleTicks { get; }
        public long PreloadTicks { get; }
        public long ExternalTicks { get; }

        public C2SpatialSettings(double cellWidth, double safetyMargin, IndexLayer layer,
            long ticksPerSecond, long predictionLimitTicks, int capacity, int fishSpokes,
            int fineCellLimit, int coarseCellLimit, int coarseRatio, long startTick,
            long visibleTicks, long preloadTicks, long externalTicks)
        {
            CellWidth = cellWidth;
            SafetyMargin = safetyMargin;
            Layer = layer;
            TicksPerSecond = ticksPerSecond;
            PredictionLimitTicks = predictionLimitTicks;
            Capacity = capacity;
            FishSpokes = fishSpokes;
            FineCellLimit = fineCellLimit;
            CoarseCellLimit = coarseCellLimit;
            CoarseRatio = coarseRatio;
            StartTick = startTick;
            VisibleTicks = visibleTicks;
            PreloadTicks = preloadTicks;
            ExternalTicks = externalTicks;
        }
    }
}
