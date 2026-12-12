#nullable enable
using System;
using System.Reflection;
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// BRIEF 场景 1：位置所有权。一次 tick 中只有 MovementController 改变 ClientPosition，
    /// ViewSync 只改 VisualPosition，View 不写回逻辑位置。
    /// </summary>
    public sealed class S01PositionOwnership : Scenario
    {
        public override string Name => "s01-position-ownership";

        public override string Requirement => "一次 tick 中只有 MovementController 改变 ClientPosition；ViewSync 只改 VisualPosition；View 不写回";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            rig.Controller.Subscribe(context.Trace);
            rig.Controller.Initialize(new Vec3(0f, 0f, 0f));
            rig.RenderFrame(0f);
            long clientWritesBeforeTick = rig.Motion.ClientPositionWriteCount;
            long visualWritesBeforeTick = rig.ViewSync.VisualWriteCount;

            // 一个逻辑 tick：只有 MovementController 写 ClientPosition。
            rig.Controller.SetJoystickInput(new Vec3(1f, 0f, 0f));
            rig.Controller.Tick(1f / 30f);

            checks.Equal(clientWritesBeforeTick + 1, rig.Motion.ClientPositionWriteCount, "一个 tick 内 ClientPosition 只应写一次");
            checks.Equal(visualWritesBeforeTick, rig.ViewSync.VisualWriteCount, "渲染帧之前不应有 VisualPosition 写入");
            checks.Near(5f / 30f, rig.Motion.ClientPosition.X, 1e-3f, "摇杆 tick 应推进 ClientPosition");

            Vec3 clientAfterTick = rig.Motion.ClientPosition;
            long clientWriteCountAfterTick = rig.Motion.ClientPositionWriteCount;

            // 一个渲染帧：只有 ViewSync 写 VisualPosition。
            rig.RenderFrame(1f / 60f);

            checks.Equal(clientWriteCountAfterTick, rig.Motion.ClientPositionWriteCount, "渲染帧不得写 ClientPosition");
            checks.True(rig.Motion.ClientPosition.Equals(clientAfterTick), "渲染帧不得改变 ClientPosition");
            checks.Equal(visualWritesBeforeTick + 1, rig.ViewSync.VisualWriteCount, "渲染帧应只有一次 VisualPosition 写入");
            checks.True(rig.View!.Transform.Position.Equals(rig.ViewSync.VisualPosition), "Transform 必须等于 ViewSync 当前值");

            // 非 MovementController 的写者必须被拒绝。
            Vec3 beforeAttempt = rig.Motion.ClientPosition;
            bool rejected = false;
            try
            {
                rig.Motion.ApplyClientPosition(new Vec3(1f, 1f, 1f), new ForeignWriter());
            }
            catch (InvalidOperationException)
            {
                rejected = true;
            }

            checks.True(rejected, "非 MovementController 写 ClientPosition 必须被拒绝");
            checks.True(rig.Motion.ClientPosition.Equals(beforeAttempt), "被拒绝的写入不得改变 ClientPosition");

            bool rebindRejected = false;
            try
            {
                rig.Motion.BindClientPositionWriter(new ForeignWriter());
            }
            catch (InvalidOperationException)
            {
                rebindRejected = true;
            }

            checks.True(rebindRejected, "禁止绑定第二个 ClientPosition 写者");

            // 依赖方向：表现对象不持有逻辑，逻辑不引用表现类型。
            checks.False(HasFieldOfType(typeof(SimulatedEntityView), typeof(EntityMotion)), "表现对象不得持有 EntityMotion");
            checks.False(HasFieldOfType(typeof(SimulatedEntityView), typeof(MovementController)), "表现对象不得持有 MovementController");
            checks.False(HasFieldOfType(typeof(SimulatedEntityView), typeof(ViewSync)), "表现对象不得持有 ViewSync");
            checks.False(HasFieldOfType(typeof(ViewSync), typeof(MovementController)), "ViewSync 只能依赖快照接口");
            checks.False(HasFieldOfType(typeof(MovementController), typeof(ViewSync)), "MovementController 只能依赖校正接口");
            checks.True(HasFieldOfType(typeof(ViewSync), typeof(IMotionSnapshotSource)), "ViewSync 应通过快照接口读逻辑");
            checks.True(HasFieldOfType(typeof(MovementController), typeof(IVisualCorrectionSink)), "MovementController 应通过校正接口通知视觉");
            checks.Note("已检查逻辑与视觉写入次数、写者校验和依赖方向。");
        }

        private static bool HasFieldOfType(Type owner, Type fieldType)
        {
            FieldInfo[] fields = owner.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            for (int i = 0; i < fields.Length; i++)
            {
                if (fieldType.IsAssignableFrom(fields[i].FieldType))
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class ForeignWriter : IClientPositionWriter
        {
        }
    }
}
