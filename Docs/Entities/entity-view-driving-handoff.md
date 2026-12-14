# 实体与表现驱动交接计划

### 2.1 本次设计评审修正

- 统一术语：技能事件坐标使用 `SkillOrigin`，不再混写 `Origin`。
- 明确 `VisualPosition` 是当前渲染位置，不是终点；Transform 不自己 lerp；`VisualOffset = VisualPosition - ClientPosition`。
- 修正“所有移动消息都有服务器时间”的错误假设：只有技能消息有时间，其它坐标无时间。
- 补充路径 index 的语义、路径重规划合并、index 先到/重复、锁期间 pending、技能视觉激活、子弹提前销毁和验收场景。
- 仍缺少真实服务器/网络时序日志和服务器路径协议细节；这些属于集成前需要确认的开放项。

## 3. 已确认的方向

1. **位置分层**：`ServerPosition`（状态同步权威）、`SkillOrigin`（技能事件权威）、`ClientPosition`（客户端模拟结果）、`VisualPosition`（渲染结果）。
2. **单一写者**：MovementController 写 `ClientPosition`；ViewSync 写 `VisualPosition`；View 不写逻辑位置。
3. **VisualPosition 是当前值**：不是终点；Transform 不自己 lerp；视觉误差用 `VisualOffset = VisualPosition - ClientPosition` 表达。
4. **index 是服务器当前目标点**：服务器正在前往 `points[index]`，`points[index+1]` 是到达后的下一点；方向为“服务器坐标 → points[index] → points[index+1]”。客户端首次/AOI 进入落在服务器坐标、目标 points[index]；新路径在 index 到达后应用；运行中同路径 index 只裁剪已消费点，不瞬移。
5. **路径没有版本号**：服务器不带 PathId/版本；客户端只能用数组前缀、首点、点数和几何连续性判断同一路径；重规划在安全点切换。
6. **锁期间任何位移都不允许**：包括技能位移、击退、闪现；击退也要先解锁再执行；锁期间坐标/路径进 pending，ViewSync 冻结，技能动画/特效继续。
7. **技能最高优先级**：`SkillOrigin` 先校正 `ClientPosition`；XZ 误差 ≤0.5m 不强制视觉修正，>0.5m 锁前对齐；技能逻辑立即开始，不等待走路。
8. **子弹 destroy 权威且不带最终位置**：停止逻辑，最后权威位置视觉收尾，不强行飞到预测终点。
9. **Y 由地形/导航决定**：客户端不直接手写 Y；`ServerPosition`/`SkillOrigin` 只信 XZ。
10. **服务器协议不可改**：Seq/Tick 是否可由服务器新增仍需确认；不能确认时只能做客户端内部序号。
11. **重规划前方守卫**：新路径入口相对当前移动方向在身后时不立即切换；保持当前段，到段末安全点再按最近点接入。服务器只发剩余后缀时按同路径合并，index 按后缀偏移映射。

## 4. 未决问题

以下问题需要继续确认，统一更新到设计 §8.7 和本文：

- 无 PathId/版本时，如何可靠识别同一路径和重规划（前缀/首点/点数/几何连续性）；前缀、后缀、前方守卫和 index 目标语义已落地，循环/重复几何歧义仍需确认。
- index 在运行中是否只作为裁剪提示；AOI 首次进入和重规划的边界。
- 锁期间 pending 坐标/路径解锁后的应用顺序（最新位置/恢复路径/再下发）。
- 击退/技能位移在锁期间记 pending 的合并和时序。
- 0.5m 内是否允许极短视觉平滑；>0.5m 且锁已生效时如何降级。
- 子弹 destroy 不带最终位置时，视觉收尾窗口和命中特效位置。
- Seq/Tick 来源：服务器字段还是客户端内部序号。
- VisualPosition 的所有权和多 View 共享策略。
- 服务器 15/20 帧时子弹位置样本的插值、外推上限和断流兜底。
- Y 地形采样频率、导航查询归属和地形缺失时的降级。
