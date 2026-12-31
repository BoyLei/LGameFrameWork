# BindDummy：按模型约定生成挂点

在 Prefab Mode 中选中**模型本身**（不是它下面的 `Root`），执行 **Tools → Art → BindDummy**。没有 `ViewSocketMap` 时会添加一份，已存在时复用。已有组件也可直接点 Inspector 的 **BindDummy**。两处调用相同的绑定逻辑。

**每次都按骨架重建整个挂点表，旧的手填项也会被替换。** 不需要预填 ID；想保留上一次结果可用 Undo。Prefab Mode 关闭 Auto Save 时记得保存。若选中场景实例，是否将覆盖应用回 Prefab 由你决定。工具不批量改资产，不生成新 Prefab。

## 美术约定与输出

基准：Stars `DevTools/SkillEditor/Editor/ExplorerWindow.cs` 的模型生产入口 `BindDummy`，查找顺序见 `CommonExtension.DepthFirst_0`。使用 Project3D 原有 `ViewSocketMap.sockets` 记录 ID 与节点引用。

1. 只在模型的直接子节点中找 `Root`。有则先写 `Root → 该节点`；没有则只写 `Root → 模型自身`，不继续找其他挂点。
2. 在 `Root` 的后代中按层级顺序深度优先查找，包含未激活节点。节点名区分大小写，重名只取首次命中，缺失跳过；不接受别名或任意 `*_D`。
3. 下列是生产入口的 18 个固定名称及写入顺序。只记录命中的项，顺序与骨骼在层级中的位置无关。

```text
Hurt_D          BackWeapon_D    Wing_D          HandWeapon_D_L  HandWeapon_D_R
WeaponRoot_D_L  WeaponRoot_D_R  WeaponHurt_D_R  WeaponHurt_D_L  Root_D
Top_D           Foot_D_R        Foot_D_L        UnitInfo_D      Bip001
Mouth_D         Mouth_D02       Mouth_D03
```

4. 命中 `Top_D` 时写入模型高度：`Top_D.position.y - Root.position.y`（世界坐标，保留正负号）。新组件初值为 2；缺少 `Top_D` 或 `Root` 时不覆盖已有高度。

这里对齐的是生产导出器的挂点与高度输出，不是另一个要求 Animancer、缺 Root 报错的单独菜单。动画组件、Model/Model_LOD1 的导出与保存属于外层调用者。挂点跟随骨骼靠 Unity 层级，无需运行时重扫。

[编辑器实现](ViewSocketMapEditor.cs) · [运行时映射](../../Game/Runtime/Features/Views/ViewSocketMap.cs) · [Editor 程序集引用](LGame.Game.Editor.asmref)
