#nullable enable
using System.Collections.Generic;
using LGame.Game.Entities.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// 测试用运动装配对象池：带残留状态（订阅、锁、pending、路径、视觉偏移）的对象
    /// 不回到库存，避免复借后收到上一轮回调或状态。生产装配由 EntitySession 负责。
    /// </summary>
    public sealed class TestMotionRigPool
    {
        private readonly Stack<TestMotionRig> stock = new Stack<TestMotionRig>();
        private readonly ITerrainHeightProvider terrain;

        public TestMotionRigPool(ITerrainHeightProvider terrain)
        {
            this.terrain = terrain;
        }

        public int StockCount => stock.Count;

        public TestMotionRig Rent() =>
            stock.Count > 0 ? stock.Pop() : TestMotionRig.Create(terrain);

        /// <summary>归还。返回 false 表示对象仍有残留状态，没有回到库存。</summary>
        public bool Return(TestMotionRig rig)
        {
            if (rig.HasLeftoverState)
            {
                return false;
            }

            rig.Reset();
            stock.Push(rig);
            return true;
        }
    }
}
