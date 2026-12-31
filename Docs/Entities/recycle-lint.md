# 回收对象提交检查

本工具只检查**纯 C# 的 `IRecycle` 对象**，不重置或回收 Unity 对象。Prefab 实例、挂载的 MonoBehaviour 和资源句柄的取消、归还和释放仍走 ResourceManager 的生命周期；不由 lint 或通用对象池调用 Destroy。纯 C# 的 `PrefabView`、请求凭证与它们指向的 Unity 资源不是同一个对象。此工具不改 `OnRecycle()`，也不把失败的 `OnRelease()` 改为可入池。

## 兼容的项目版本

本版本依赖 `Recyclable.IsInUse`、`RecycleFactory.Borrow/Submit`、`FactoryBase.Borrow/ReleaseObject` 和 `FactoryObject.ReleaseInFactory()`。旧版接口和新规则不要混用；提交新规则时要让暂存快照包含相应运行时代码。单独保存工具文件不会自动启用检查。

## 使用

依赖 Git、Python 3 和 .NET 10 SDK。分析器使用 SDK 自带的 Roslyn，不启动 Unity，不下载 NuGet 包，不影响 Unity Player 或运行时程序集。

- **只读检查和代码评审**在 Project3D 根目录运行 `python3 Tools/recycle_lint.py --check`，不自动补写源码。已授权的实现任务用 `python3 Tools/recycle_lint.py` 补齐可安全修复的漏项并重查，不会暂存。看到 `P3D001`（清理路径）、`P3D002`（借用或业务状态）或 `P3D003`（实体钩子内创建实体）时按诊断定位，不把未运行或失败算作通过。
- **自动修复范围：** 只给能安全处理的普通私有值字段或字符串字段补 `this.field = default;`，并立即重查。资源引用、句柄、事件、集合的业务清理，以及需要跨分支调整的代码，由开发者在 `OnRelease()` 按实际所有权修复后再检查。自动补值不能代替归还资源、解绑事件或取消请求。
- **本机 Git：** 确认没有现用本地 hook 后运行 `git config --local core.hooksPath Tools/git-hooks`。原先没有该配置时，要停用可执行 `git config --local --unset core.hooksPath`。此设置不随仓库同步；已有自定义 hook 的其他机器不要覆盖，应从现用 pre-commit 调用 `python3 Tools/recycle_lint.py --staged`。
- **提交行为：** hook 从暂存区读取源码；安全补齐后重新检查，只在对应工作文件与暂存版本完全一致时回写并暂存补丁。文件有未暂存改动时拒绝自动覆盖，手工修复并选择性暂存后再提交。还有未解决诊断时拒绝提交。手动预览暂存区可用 `--staged --check`，不会补写或暂存。未改适用 C# 的提交不跑此检查。
- **PR：** 仓库的 `Recycle lint` 工作流只检查、不写回。要禁止绕过本地 hook 后合入，还需在 GitHub 将该检查设为分支必需检查。本次不改变远端仓库设置。

## 规则配置

这是 lint 工具自己的配置，和工具源码放在同一目录：[Tools/RecycleLint/rules.json](../../Tools/RecycleLint/rules.json)。不读 Unity 项目设置，也没有另一份项目级覆盖。

| 配置项 | 行为 |
| --- | --- |
| `enabled` | 总开关。设为 `false` 时不执行规则或修复，返回时会明确说明检查未运行。 |
| `rules.entityHookCreation.enabled` | 独立启用实体创建调用检查（P3D003），只诊断、不改代码。 |
| `rules.onRelease.enabled` | `true` 启用；`false` 跳过这条规则并明确打印未检查。 |
| `rules.onRelease.autoFix` | `true` 允许补安全漏项；`false` 只报错，不写回。CLI 的 `--check` 始终不写回。 |
| `rules.onRelease.exemptions` | 只在确实需要豁免时按完全限定类型名填写 `skipMembers` 和原因，不支持整类豁免或通配符。 |
| `rules.onRelease.cleanupChecks` | 在实际所有者的入口检查指定字段，不是豁免。默认验证正常退出；有 `beforeCall` 时必须在到达指定调用前完成重置。结束标记可用 `expectTrue`。 |

**要检查的成员名单不用填。** 每次从源码自动识别每个类**自己声明**的实例字段、有存储的自动属性和事件。父类负责父类的成员，子类负责子类新增的成员；继承不转移清理责任，清单也不会把同一个成员重复列到子类名下。必要的基类释放调用仍按运行时契约和测试验证，不由子类字段规则代替。静态字段、局部变量和无存储的计算属性不属于单次借用。用下面的命令生成清单（包含跳过原因），不改配置或源码，关掉检查规则时也可以列：

```bash
python3 Tools/recycle_lint.py --list-members > /tmp/recycle-members.json
```

手动检查读当前文件；提交钩子读暂存区中的配置。修改并暂存配置时，会用新配置只读复查整个适用范围，不自动修改其他文件。未知规则名或拼错的键会报配置错误，不会静默跳过。

后续若要加 `OnRecycle` 检查，先实现并测试该生命周期的诊断和安全修复，再加入独立的 `rules.onRecycle` 开关。配置不是可执行脚本；目前没有 `onRecycle` 规则，也不改变运行时。

## 借用和业务状态写入限制

- `IRecycle.IsInUse` 只读；唯一的自动属性声明在 `Recyclable`，默认 false，setter 为 internal。清单只在声明类下列它一次，不要求子类在 OnRelease 再清一次。
- `P3D002` 核对属性声明和 `RecycleFactory.Borrow<T>()` 返回的局部变量在返回前是否置 true。写入位置以 Roslyn 的属性引用和所在类型符号为准，只放行实际的 `LGameFramework.Core.RecycleFactory`。普通读取、其他类型的同名属性不会误报，同名的其他工厂也不会被放行。
- `IFactoryObject.IsEnded` 只读，唯一的自动属性由 `FactoryObject` 声明。`P3D002` 只放行实际的 `FactoryBase<TObject>` 写入，并检查受保护的无参 `Borrow<T>()` 返回的局部变量已置 false；`P3D001` 检查 `ReleaseObject` 调用 `FactoryObject.ReleaseInFactory()` 前已将同一个对象置 true。
- 赋值、复合赋值、对象初始化、嵌套解构、闭包和局部函数中的越权写入都会被拒绝。对属性直接使用 `ref/out`、引用别名或布尔自增减本来就不合法，lint 也能单独标出对应的属性位置。不会自动修正这些操作。
- `P3D001` 检查私有的 `Submit(item)` 在 `Enqueue` 前是否已将同一对象的状态置 false。提交不是入池，帧末 `OnRecycle` 仍须成功。两类诊断均服从现有总开关和 `rules.onRelease.enabled`；关闭检查不会改变运行时代码。
- 运行 `python3 Tools/RecycleLint/test_recycle_lint.py` 可复验静态规则及临时仓库的真实提交钩子；测试不会提交当前项目。

- `P3D004` 只允许工厂释放流程调用业务对象的回收提交入口，拦截直接调用或取成委托的绕过方式（含友元测试）。使用工具内的 `rules.factorySubmission.enabled` 单独启停；不自动修复。

## 实体钩子创建限制

`P3D003` 从 Game Runtime 中 `Entity.OnCreate` / `OnRelease` 及其真实覆写出发，按 Roslyn 符号检查 `EntityFactory.Create`、`EntitySession.Create`，也检查显式使用 `IFactory<Entity>` 的创建调用（项目内的 EntityFactory 不提供裸实体借出）。静态可定位的同类非虚辅助方法和已调用的局部函数也会跟进，递归调用不重复展开。配置查询、实体查询以及其他类同名的 `Create` 不在限制内。违规调用应移到业务层，不由工具自动改写。

检查不是完整运行时调用图。不推断委托、匿名回调、跨类转发、动态派发或反射行为；有些 Unity 宏和缺少引用的重载可能无法解析。测试目录不执行本规则，模拟回调重入的 PlayMode 用例仅用于验证底层隔离。暂存检查在运行时源码快照中分析，`rules.onRelease.enabled` 不控制这条规则。

## 检查边界

- 字段清理检查覆盖 Game Runtime、Framework Runtime 和 AddressableResources Runtime。另对框架的三个友元测试目录 `Assets/LGameFramework/Tests/EditMode`、`Assets/Game/Tests/EditMode`、`Assets/Game/Tests/PlayMode` 检查两种状态的写入，不检查其业务字段。测试目录解析时启用 `UNITY_EDITOR` 和 `UNITY_INCLUDE_TESTS`。其他测试、Editor、示例和第三方插件不在范围内。通过类型符号识别 `IRecycle` 和继承者，包括字段、事件和有存储的属性。
- 新的实例状态默认要清理。追踪 `OnRelease()` 的正常出口，支持直接重置、常见集合的 `Clear()`、确定的同对象辅助方法、显式调用基类、条件分支和常见 `finally` 清理。只在某一分支清、只在 `OnRecycle()` 清、清完又写回，都不算通过。无法证明的复杂路径先报错，不能通过在任意位置写一行赋值压掉警告。
- 实体和 View 的基础字段按 Roslyn 符号查各自覆写的 `FactoryObject.ReleaseInFactory`，不再查工厂对这些字段的写入；Prefab 纯 C# 请求凭证查自己的 `Release`、`TryRecycle` 或 `EndInstance` 到约定调用的路径；资源模块内部的 `PrefabRecord` 查其覆写的 `OnRecycle`。这些路径都不是豁免，不自动改写其业务清理，也不等于已启用一条全局 `OnRecycle` 规则。
- 只保留真正特殊的成员：跨借用单调递增的 View 版本、构造时缓存的凭证回调、等在途回调退出的计数。计数由现有运行时校验，不能通过把旧回调计数强行清零来放行。新增字段不会自动豁免。
- `Entity.OnRelease()` 继续保持抽象。子类钩子仍能读取原来的 `EntityId` 和 `Position`；实体在自己的 `finally` 清掉身份，`ViewObject` 在自己的 `finally` 清掉 `Owner`。`IsEnded` 只在 `FactoryObject` 下检查一次，不给各个子类重复分配。这些配置入口只诊断，不自动补值；普通子类的安全私有字段仍按原规则自动补齐。
- 静态检查只证明支持范围内的重置语句，不能证明外部资源真的归还、事件退订成功、运行时反射或 Unity 编译宏下的所有路径。涉及这些行为仍用实际释放／复借测试验收。帧尾 `OnRecycle()` 仍是后备，不替代正常释放；实体或 View 的 `OnRelease()` 抛错时不提交正常回收，由 `RecycleFactory.Quarantine` 结束借用并隔离至对应回收批次或关停。P3D002 限制写入者，异常隔离和不复借由定向行为用例验证。
