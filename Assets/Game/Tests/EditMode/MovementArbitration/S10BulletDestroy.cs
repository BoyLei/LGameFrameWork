#nullable enable
using LGame.Game.Bullets;
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// BRIEF 场景 10：子弹 destroy。服务器 destroy 不带最终位置；立即停止逻辑，
    /// 在最后权威/当前视觉位置收尾，不继续伤害、不复活、不反向飞。
    /// </summary>
    public sealed class S10BulletDestroy : Scenario
    {
        private const float LogicStep = 0.05f;
        private const float LogicSpeed = 100f;

        public override string Name => "s10-bullet-destroy";

        public override string Requirement => "服务器 destroy 不带最终位置：立即停止逻辑，最后权威位置视觉收尾，不继续伤害、不复活、不反向飞";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;
            var registry = new BulletRegistry();
            var predictedTarget = new Vec3(100f, 0f, 0f);

            bool spawned = registry.TrySpawn(1, Vec3.Zero, 0f, predictedTarget, LogicSpeed, out BulletRuntime bullet);
            checks.True(spawned, "应能创建子弹");

            // 服务器 15 帧位置样本：每 1/15 秒前进 2 米。
            for (int i = 1; i <= 4; i++)
            {
                checks.True(registry.TryRoutePosition(1, new Vec3(2f * i, 0f, 0f), i / 15f), "位置样本应被接受");
            }

            // 逻辑沿客户端预测轨迹推进两帧，尚未命中。
            checks.False(bullet.TickLogic(LogicStep, predictedTarget, 1f), "未到达目标时不应命中");
            checks.False(bullet.TickLogic(LogicStep, predictedTarget, 1f), "未到达目标时不应命中");
            checks.Near(10f, bullet.LogicPosition.X, 1e-3f, "逻辑位置应沿预测轨迹推进");

            BulletVisualState beforeDestroy = bullet.Render(0.3f);
            checks.Near(6f, beforeDestroy.Position.X, 1e-3f, "视觉应按位置样本插值，不逐样本固定时长补间");
            checks.False(beforeDestroy.IsTail, "销毁前不应处于收尾");

            // 提前销毁：远未到达预测终点。
            checks.True(registry.TryRouteDestroy(1, 0.3f), "服务器销毁应被接受");
            checks.True(bullet.IsDestroyed, "子弹应立即销毁");
            checks.Near(94f, bullet.EarlyDestroyDistance ?? 0f, 1e-3f, "应记录提前销毁距离");

            // 逻辑立即停止：不再推进、不再造成伤害。
            Vec3 logicAtDestroy = bullet.LogicPosition;
            checks.False(bullet.TickLogic(LogicStep, predictedTarget, 1f), "destroy 后不得继续造成伤害");
            for (int i = 0; i < 40; i++)
            {
                bullet.TickLogic(LogicStep, predictedTarget, 1f);
            }

            checks.Equal(0, bullet.HitCount, "destroy 后不得产生任何伤害");
            checks.True(bullet.LogicPosition.Equals(logicAtDestroy), "destroy 后逻辑位置不得继续推进");

            // 视觉收尾：停在销毁时的位置，不飞向预测终点，也不反向飞。
            Vec3 tailPosition = bullet.Render(0.35f).Position;
            checks.Near(6f, tailPosition.X, 1e-3f, "收尾应停在销毁时的视觉位置");
            checks.True(tailPosition.X < predictedTarget.X - 1f, "不得飞向客户端预测终点");
            for (float now = 0.36f; now <= 0.6f; now += 0.02f)
            {
                BulletVisualState tail = bullet.Render(now);
                checks.True(tail.Position.Equals(tailPosition), "收尾期间位置不得变化");
                checks.True(tail.IsTail, "应处于收尾阶段");
            }

            checks.True(bullet.IsTailFinished, "收尾应在窗口内结束");

            // 迟到与重复消息：拒绝复活。
            checks.Near(8f, bullet.LastAuthoritativePosition.X, 1e-3f, "最后权威位置应是最新收到的样本");
            checks.False(registry.TryRoutePosition(1, new Vec3(10f, 0f, 0f), 0.4f), "已销毁的子弹应拒绝迟到位置");
            checks.Near(8f, bullet.LastAuthoritativePosition.X, 1e-3f, "迟到样本不得改变最后权威位置");
            checks.False(registry.TrySpawn(1, Vec3.Zero, 0.5f, predictedTarget, LogicSpeed, out _), "已销毁的 RuntimeId 不得复活");
            checks.False(registry.TryRouteDestroy(1, 0.5f), "重复销毁应幂等");
            checks.Near(6f, bullet.Render(0.6f).Position.X, 1e-3f, "重复销毁不得改变收尾位置");

            // 迟到销毁：停在当前视觉位置，不飞回最后权威样本。
            registry.TrySpawn(3, Vec3.Zero, 0f, predictedTarget, LogicSpeed, out BulletRuntime late);
            for (int i = 1; i <= 5; i++)
            {
                registry.TryRoutePosition(3, new Vec3(2f * i, 0f, 0f), i / 15f);
            }

            BulletVisualState lateBefore = late.Render(0.3f);
            checks.Near(6f, lateBefore.Position.X, 1e-3f, "迟到销毁前应位于 6m");
            checks.Near(10f, late.LastAuthoritativePosition.X, 1e-3f, "最后权威位置已到 10m");
            registry.TryRouteDestroy(3, 0.3f);
            for (float now = 0.3f; now <= 0.5f; now += 0.05f)
            {
                checks.True(late.Render(now).Position.Equals(lateBefore.Position), "迟到销毁不得反向或正向补飞");
            }

            // 对照组：未销毁的子弹沿预测轨迹会命中，证明「不继续伤害」不是偶然。
            registry.TrySpawn(2, Vec3.Zero, 0f, predictedTarget, LogicSpeed, out BulletRuntime control);
            bool controlHit = false;
            for (int i = 0; i < 40 && !controlHit; i++)
            {
                controlHit = control.TickLogic(LogicStep, predictedTarget, 1f);
            }

            checks.True(controlHit, "未销毁的子弹应能命中");
            checks.Equal(1, control.HitCount, "对照组应产生一次伤害");
            checks.Note("destroy 是权威且不带终点：逻辑立即停止，视觉只在当前权威位置做短收尾。");
        }
    }
}
