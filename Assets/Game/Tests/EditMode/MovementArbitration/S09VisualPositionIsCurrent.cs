#nullable enable
using System;
using System.Reflection;
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// BRIEF 场景 9：VisualPosition 是当前值。模拟 Transform 每帧读取 VisualPosition，
    /// 不自己 lerp；VisualOffset 归零后两者一致。
    /// </summary>
    public sealed class S09VisualPositionIsCurrent : Scenario
    {
        private const float Frame = 1f / 60f;

        public override string Name => "s09-visual-position-current";

        public override string Requirement => "Transform 每帧读取 VisualPosition，不自己 lerp；VisualOffset 归零后两者一致";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            rig.Controller.Initialize(new Vec3(0f, 0f, 0f));
            rig.RenderFrame(0f);

            checks.Near(0f, rig.ViewSync.VisualOffset.LengthXZ, 1e-6f, "初始视觉差应为 0");

            // 服务器校正产生视觉差：视觉位置是当前值，落后于逻辑终点。
            rig.Controller.OnServerPosition(new Vec3(2f, 0f, 0f));
            checks.Near(-2f, rig.ViewSync.VisualOffset.X, 1e-3f, "校正误差应记入 VisualOffset");
            checks.Equal(CorrectionPolicy.CatchUp, rig.ViewSync.Policy, "中等误差应按速度追赶");
            checks.Near(2f, rig.Motion.ClientPosition.X, 1e-4f, "逻辑位置应立即校正");

            long applyCountBefore = rig.View!.ApplyCount;
            long frameCountBefore = rig.ViewSync.FrameCount;
            long visualWritesBefore = rig.ViewSync.VisualWriteCount;
            bool transformMatchesVisual = true;
            bool transformDeltaMatches = true;
            bool sawLagBehindTarget = true;
            Vec3 previousVisual = rig.ViewSync.VisualPosition;
            Vec3 previousTransform = rig.View!.Transform.Position;
            int frames = 0;

            for (int i = 0; i < 120; i++)
            {
                rig.RenderFrame(Frame);
                frames++;

                Vec3 visual = rig.ViewSync.VisualPosition;
                Vec3 transform = rig.View.Transform.Position;
                if (!transform.Equals(visual))
                {
                    transformMatchesVisual = false;
                }

                float visualDelta = Vec3.DistanceXZ(previousVisual, visual);
                float transformDelta = Vec3.DistanceXZ(previousTransform, transform);
                if (System.MathF.Abs(visualDelta - transformDelta) > 1e-5f)
                {
                    transformDeltaMatches = false;
                }

                if (rig.ViewSync.VisualOffset.LengthXZ > 0.1f && transform.Equals(rig.Motion.ClientPosition))
                {
                    sawLagBehindTarget = false;
                }

                previousVisual = visual;
                previousTransform = transform;
            }

            checks.True(transformMatchesVisual, "每帧 Transform 必须等于 ViewSync 当前 VisualPosition");
            checks.True(transformDeltaMatches, "Transform 的变化量必须等于 ViewSync 的变化量（不得自己插值）");
            checks.True(sawLagBehindTarget, "追赶期间 Transform 应停在当前值而不是直接跳到终点");
            checks.Equal((long)frames, rig.View!.ApplyCount - applyCountBefore, "每帧应恰好应用一次视觉状态");
            checks.Equal((long)frames, rig.ViewSync.FrameCount - frameCountBefore, "每个渲染帧应推进一次帧计数");
            checks.Equal((long)frames, rig.ViewSync.VisualWriteCount - visualWritesBefore, "每个渲染帧应恰好写一次 VisualPosition");
            checks.Near(0f, rig.ViewSync.VisualOffset.LengthXZ, 1e-4f, "视觉差应归零");
            checks.Equal(CorrectionPolicy.None, rig.ViewSync.Policy, "归零后策略应为 None");
            checks.NearXZ(rig.Motion.ClientPosition, rig.ViewSync.VisualPosition, 1e-3f, "归零后视觉与逻辑应一致");

            // 普通移动：VisualOffset 恒为 0，视觉位置等于逻辑位置。
            rig.Controller.OnPathPoints(new[] { new Vec3(2f, 0f, 0f), new Vec3(12f, 0f, 0f) });
            rig.Controller.OnPathIndex(0);
            for (int i = 0; i < 10; i++)
            {
                rig.Controller.Tick(1f / 30f);
                rig.RenderFrame(Frame);
                checks.Near(0f, rig.ViewSync.VisualOffset.LengthXZ, 1e-6f, "普通移动时 VisualOffset 必须为 0");
                checks.True(rig.View.Transform.Position.Equals(rig.Motion.ClientPosition), "普通移动时视觉位置等于逻辑位置");
            }

            // 表现对象不持有自己的位置或目标状态。
            FieldInfo[] viewFields = typeof(SimulatedEntityView).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            for (int i = 0; i < viewFields.Length; i++)
            {
                Type fieldType = viewFields[i].FieldType;
                bool isCounter = fieldType == typeof(long) || fieldType == typeof(int);
                checks.True(
                    fieldType == typeof(SimulatedTransform) || isCounter,
                    $"表现对象只允许持有 Transform 与计数器，不得持有位置/目标/插值状态：{viewFields[i].Name} ({fieldType.Name})");
            }

            checks.Note("Transform 只应用 ViewSync 每帧给出的当前值；追赶期间它落后于 ClientPosition。");
        }
    }
}
