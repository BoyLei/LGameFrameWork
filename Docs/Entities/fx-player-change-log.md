# FX 设计变更日志

## 2026-12-15：FxPlayer 职责、24 条需求与挂点更新

- **本次范围：** [FxPlayer 设计](fx-player-design.md)、[Stars FX 参数需求](stars-fx-parameter-requirements.md)、[FX 配置 Lint TODO](fx-config-lint-todo.md)，以及[狗子独立复审](stars-fx-parameter-review-dog.md)和[强子独立复审](stars-fx-parameter-review-qiangzi.md)。Stars 比对基线为 `BoyLei/Stars@766727b6a6fa3bf7d4b0fd86695895fe16dc7963`；源码、检入导出配置和 Project3D 决策彼此区分。
- **需求状态：** FX-001～019、FX-021～024 已记录首版能力或责任边界，配置单位、默认值、优先级等未拍板处仍以需求表为准。FX-020 暂定沿用实际映射成 `Broken` 的退出请求停止，不等于所有 Reset、跳段、普通退场或 Recover 都停止；与 FX-019 的阶段结束开关独立。本轮不把 Stars 的现有缺陷转成 Project3D 需求。
- **挂点更新的两条路径：** 普通附件走父子层级继承；只跟位置的 FX 初始采样配置槽点后跟角色根平移，不逐帧追骨骼。确实要解耦位置和朝向的实例，在动画姿态写入后读取缓存的槽点或目标，更新自己的外层挂点。换模时前者按槽位迁挂，后者换缓存引用；两者都保留当次播放和 Prefab 根的美术 local TRS。缺槽时按 FX-002 回退并告警，未配置槽点时正常走宿主根。
- **Lint 待办：** 持续面向相机和持续面向施法者互斥，只记录为配置校验 TODO，尚未实现。仅跟朝向或瞬时面向施法者不触发这条校验。
- **核验与边界：** 双人静态复审意见随文档归档；核对 24 个编号、确认和暂定标记、两条挂点路径、Markdown 相对链接、UTF-8/LF 与提交文件范围。配置样本不等于运行结果。本次仅发布文档，没有修改运行时代码、接入 Lint、运行 Unity 或验证性能。
