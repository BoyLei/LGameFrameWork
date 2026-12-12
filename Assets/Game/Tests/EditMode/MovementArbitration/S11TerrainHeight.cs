#nullable enable
using LGame.Game.Entities.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// BRIEF 场景 11：Y 由地形决定。XZ 来自移动，Y 来自地形 provider；
    /// 服务器坐标与技能坐标的 Y 不参与逻辑，客户端不手写 Y。
    /// </summary>
    public sealed class S11TerrainHeight : Scenario
    {
        public override string Name => "s11-terrain-y";

        public override string Requirement => "XZ 来自移动，Y 由地形 provider 决定；不手写 Y；服务器与技能 Y 不可信";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;
            var terrain = new AnalyticTerrain();
            TestMotionRig rig = TestMotionRig.Create(terrain);
            rig.Controller.Initialize(new Vec3(3f, 0f, 4f));
            rig.RenderFrame(0f);

            checks.Near(terrain.SampleHeight(3f, 4f), rig.Motion.ClientPosition.Y, 1e-4f, "初始 Y 应来自地形");

            // 服务器坐标带一个明显错误的 Y。
            rig.Controller.OnServerPosition(new Vec3(6f, 999f, 8f));
            checks.Near(terrain.SampleHeight(6f, 8f), rig.Motion.ClientPosition.Y, 1e-4f, "逻辑 Y 应来自地形");
            checks.True(rig.Motion.ClientPosition.Y < 100f, "不得沿用服务器 Y");
            checks.Near(999f, rig.Motion.ServerPosition.Y, 1e-3f, "服务器坐标保留原值，但只信 XZ");
            checks.True(rig.Motion.HasServerPosition, "应标记已有服务器坐标");

            // 技能原点带一个明显错误的 Y。
            rig.Controller.OnSkillCast(new SkillCastMessage(1, 0f, new Vec3(10f, -500f, 10f), 0.2f, false));
            checks.Near(terrain.SampleHeight(10f, 10f), rig.Motion.ClientPosition.Y, 1e-4f, "技能原点的 Y 不得成为逻辑 Y");
            rig.Controller.Tick(0.3f);

            // 路点带任意 Y。
            Vec3[] path =
            {
                new Vec3(10f, 12345f, 10f),
                new Vec3(20f, 12345f, 10f)
            };
            rig.Controller.OnPathPoints(path);
            rig.Controller.OnPathIndex(0);

            for (int i = 0; i < 12; i++)
            {
                rig.Controller.Tick(1f / 30f);
                rig.RenderFrame(1f / 60f);

                Vec3 client = rig.Motion.ClientPosition;
                checks.Near(terrain.SampleHeight(client.X, client.Z), client.Y, 1e-4f, $"tick {i} 逻辑 Y 应来自地形");

                Vec3 visual = rig.ViewSync.VisualPosition;
                checks.Near(terrain.SampleHeight(visual.X, visual.Z), visual.Y, 1e-4f, $"tick {i} 视觉 Y 应来自地形");
                checks.Near(0f, rig.ViewSync.VisualOffset.Y, 1e-6f, "视觉偏移不带 Y");
            }

            checks.Note("已校验初始化、状态校正、技能原点和路径推进的地形高度。");
        }
    }
}
