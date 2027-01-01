# Starfall（Windows 本地工作区）· 交接（Phase5 证据局部订正）

> 暂定交接 v1（2027-01-01）。**证据范围**：旧 Windows 类型/成员声明摘录、asmdef 文本、文档标题，加上 Windows **Phase5 稳定快照 2027-01-01** 的**节选实际方法体**（`StarfallGame*.cs`、`HuntAtlas.cs`、`HuntUnit.cs`、`Combat/Spawns/Timeline/Controls` 片段）和历史报告节选（`Docs/Starfall/phase5-evidence.md`、`phase5.md`、`camera5.md`）。这些是选段，不是完整源码、完整方法体或完整报告，也不是本轮在 Windows/Mac 上重新编译或运行。模块代码本身**仅存在于 Windows 本地工作区**，Mac 工作区无这些路径；本轮只改本文档，未运行 Unity、编译、测试、Mermaid 渲染、shell 或网络。本文不宣称完整验收通过。

## 0. 导航

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `starfall-windows`（见 [模块导航](../MODULES.md) 的 Windows 本地工作区表与 [MODULES.json](../MODULES.json)） |
| 状态 | `legacy`，Windows-only、活跃未冻结；旧声明证据 HEAD `08d90f7`（2027-01-01），Phase5 为 2027-01-01 本地可变快照的选段证据 |
| 负责人 | 未提供，待 Windows 侧确认 |
| 基线 | Windows 本地 Phase5 稳定快照 2027-01-01（旧声明证据 HEAD `08d90f7`）；非 Mac 提交，非已验收最终版本；仅有节选源码与历史报告 |
| 职责 | Windows 本地单人 Starfall 试玩/演示（入口 `StarfallGame` 等；`Docs/Starfall/phase5.md:1-3,9-26`）。已证实为**本机单人适配**，不是原服服务器实现，也不代表已接入未来框架/网络；详见 1.4 |
| 源码目录（仅 Windows） | `Assets/Game/Runtime/Features/Starfall/**`、`Assets/Game/Editor/Starfall/**`、`Assets/Game/StarfallAudio/**`、`Assets/Game/Content/Modules/Starfall/**`（玩法资产）、`Assets/Scenes/Starfall/**`（场景）。Phase5 只提供部分源文件节选；后两者资源目录内容与 GUID 未验证 |
| 程序集 | `LGame.Game.Starfall`（Runtime）、`LGame.Game.Starfall.Cast`、`LGame.Game.Starfall.Editor`（仅 Editor）、`LGame.Game.Starfall.Cast.Editor`（仅 Editor）；引用见 1.1 |
| 配置/资源 | 运行时由 `Configure(..., TextAsset settings, ...)` 注入配置并交给 `HuntAtlas.Read(expedition)`（`StarfallGame.cs:80-82,101`）；场景路径按 `atlas.maps[to].scene + ".unity"` 加载（`StarfallGame.cs:219-222`）。实际 `Expedition.json` 资产、Prefab/场景引用、GUID、Addressables 条目仍未提供；旧索引中 `Assets/Game/Config/Starfall` 为 `[not found]` |
| 直接依赖 | 编译引用见 1.1。已选正文实际使用：`Stars.Rendering.Compatibility`（`StarsArtParitySession`，`StarfallGame.cs:120-124,227-228`）、`Cinemachine`（`Cinemachine.Utility.Damper.Damp`，`StarfallGame.cs:554-568`）、`LGame.Game.Starfall.Cast` 的 `HuntActor`（`HuntUnit.cs:93-98`；`StarfallGame.Timeline.cs:115,133`）、`AppMain.Instance.Resources` 检查（`StarfallGame.cs:97-100`）。`AddressableResources.Runtime`、Animancer/AnimancerPro、UnityEngine.UI 仅见 asmdef 引用，已选正文未见直接调用；模块级 `dependencies` 仍不填写 |
| 现有文档 | 见 0.1；均为 Windows 文档，Mac 工作区无正文，仅 Phase5 节选可见 |
| 测试入口 | **缺口/历史报告**：Windows 证据未列出 Starfall 专属测试文件，`testPaths` 为空；`Docs/Starfall/module-tests.md` 仅见标题。Phase5 报告是 Windows Editor 内的历史脚本验收记录，不是本轮新运行或 Mac 可复跑的测试 |
| 交付规则 | [模块交付规范](../MODULE_DELIVERY.md)、[模块文档模板](../MODULE_TEMPLATE.md) |

### 0.1 现有 Windows 文档（相对链接；Mac 工作区不可见目标内容）

除注明 Phase5 节选外，其余文档仅有标题证据、正文未读取；Phase5 节选本身也不是全文：

- [Docs/Starfall/phase5-evidence.md](../../Starfall/phase5-evidence.md)：**已读节选（1-45 行）**：本轮 Editor 验收与边界、正式入口、三章无补发巡猎（1156.1 秒/19 分 16 秒历史记录、第二章 t=704.2 倒地、寻路卡点与 nav5 定向复测）、刷新/成长/控制证据、逐招与画面统计
- [Docs/Starfall/phase5.md](../../Starfall/phase5.md)：**已读节选（1-30 行）**：单人试玩入口与菜单、游装三份巡猎建议路线、本地成长/存档与限制（枪炮 31 缺少天赋 31050 对应完整程序，不开放）
- [Docs/Starfall/camera5.md](../../Starfall/camera5.md)：**已读节选（1-26 行）**：远征相机本地交互、原客户端依据来源、本地取舍与核对入口
- [Docs/Starfall/README.md](../../Starfall/README.md)：标题「星落远征」，章节含快速看职业和转职、在 Unity 里看怪物、启动、正式巡猎路线、第一次出发、操作、本轮结果、开发和证据
- [Docs/Starfall/next-round.md](../../Starfall/next-round.md)：后续优先事项、当前可复查入口、还需的原始依据、回归门槛
- [Docs/Starfall/source-map.md](../../Starfall/source-map.md)：配置映射与运行边界、关卡与角色、角色与战斗链路、行为实现和未证实部分、原时序核查
- [Docs/Starfall/module-tests.md](../../Starfall/module-tests.md)：验收索引、最新常速复测、执行记录、重跑方法、历史独立包证据

仅见于索引/MODULES.json、正文未提供或未读取的文档（状态待 Windows 侧确认）：

- [Docs/Starfall/phase4.md](../../Starfall/phase4.md)：标题「常速复测与职业分支」（`:1`）；Phase4 历史证据，不是 Phase5 当前运行
- [Docs/Starfall/module-plan.md](../../Starfall/module-plan.md)、[module-review.md](../../Starfall/module-review.md)、[module-changes.md](../../Starfall/module-changes.md)

Phase5 报告引用的附件（`manual5.txt`、`manual5-cleardown.txt`、`Patrol/20270101-105942/**`、`nav5.txt`、`scene5.md`、`stats5.md`、`progress5.txt`、`spawn-origin.md`、`server-trace.md`、`punch-source.md`、`impact-source.md` 等）本轮只见到引用，未取得正文，不能视为已核对证据。

相关上游/导航文档（证据已给标题，正文未读）：

- [Starfall-ArtParity-Integration.md](../../StarsMigration/Starfall-ArtParity-Integration.md)：标题「Starfall 画质对齐：源码证据与独立适配方案（待编译/视觉验收）」
- [final-validation-summary.md](../../StarsMigration/final-validation-summary.md)：标题「Stars art migration: current verification」

## 1. 设计（仅已证实部分）

> 路径约定：本节及后文源码短名均指 Windows 工作区 `Assets/Game/Runtime/Features/Starfall/` 下文件（如 `StarfallGame.*.cs`、`HuntAtlas*.cs`、`HuntUnit.cs`），编辑器源码位于 `Assets/Game/Editor/Starfall/`，文档位于 `Docs/Starfall/`；行号为 Phase5 快照节选行号。

### 1.1 程序集编译引用（已证实，来自 asmdef 文本）

```mermaid
flowchart LR
    SF["LGame.Game.Starfall<br/>Runtime"] --> LG["LGame.Game"]
    SF --> FW["LGameFramework.Runtime"]
    SF --> AR["AddressableResources.Runtime"]
    SF --> CAST["LGame.Game.Starfall.Cast"]
    SF --> SRC["Stars.Rendering.Compatibility"]
    SF --> EXT1["Cinemachine · URP Core/Universal · UnityEngine.UI（外部）"]

    CAST --> LG
    CAST --> ANP["LGame.Game.Animations.AnimancerPro"]
    CAST --> ANC["Animancer（外部）"]

    ED["LGame.Game.Starfall.Editor<br/>Editor only"] --> SF
    ED --> CAST
    ED --> CE["LGame.Game.Starfall.Cast.Editor<br/>Editor only"]
    ED --> GE["LGame.Game.Editor"]
    ED --> LG
    ED --> SRC
    ED --> EXT2["URP Core/Universal · UnityEngine.UI（外部）"]

    CE --> CAST
    CE --> ANC

    SRC --> URP["URP Core/Universal"]
    SRC -->|"autoReferenced"| UP["Unity 编译引用自动可用"]
```

边界说明：

- 程序集引用只证明编译可见性。Phase5 节选已证明部分实际调用（下），但未证明 `AppMain` 完整启动链、`ResourceManager`/Addressables 加载归还、Animancer/AnimancerPro、Editor 工具实际行为或场景装配。
- 兼容层：`StarfallGame` 实际构造 `StarsArtParitySession(view, isolatedPipeline)`，改写其 `Settings` 并调用 `ApplyProfile(profiles[to], atlas.maps[to].scene)`（`StarfallGame.cs:119-124,227-228`），证实对 `Stars.Rendering.Compatibility` 会话 API 的真实调用；`Stars.Rendering.Compatibility` 声明见 1.5。是否等同于模块级 `stars-compatibility-windows` 依赖、会话如何恢复以及渲染特征/pass 行为仍未由所选正文证实，因此 `dependencies` 仍为空。
- `LGame.Game.Starfall.Cast` 的引用与 `HuntActor` 使用已部分证实：`HuntUnit` 构造保存 `Actor`/`Root`（`HuntUnit.cs:93-98`），`StartTimeline`/`StopTimeline` 调用 `u.Actor.Move(false)`/`u.Actor.EndTimeline()`（`StarfallGame.Timeline.cs:115,133`），`HuntUnit.Spawn` 调用 `Actor.Move(false)`（`HuntUnit.cs:116`）。Cast 下只提供了 `HuntActor` 声明摘录，Animancer/AnimancerPro 在 Cast 内部的调用时机与所有权未证实。
- 证据中 `Assets/StarsCompatibility/Animation/AnimancerGraphAdapter.cs` 只有声明摘录，所属 asmdef 未提供，Starfall 是否可访问未知。
- `LGame.Game.Starfall` 与 `Cinemachine` 的编译引用外，已证实 `LateUpdate` 使用 `Cinemachine.Utility.Damper.Damp` 参与相机阻尼和回位（`StarfallGame.cs:543-568`）；完整 Cinemachine Brain/过场混合未接入（`Docs/Starfall/camera5.md:22` 历史报告说明）。
- `AppMain.Instance.Resources` 的非空检查（`StarfallGame.cs:97-100`）证明启动依赖 `UnityAppEntry` 先初始化，但所选正文未见对 `ResourceManager`/Addressables 的实际加载、释放或句柄调用；不能据 asmdef 推断资源系统已接入。

### 1.2 已证实类型关系（声明 + Phase5 节选方法体）

以下保留原声明级类图；Phase5 节选方法体/字段新证实的关系见 1.2.1。图中只列证据中可确认的类型、修饰符、继承/实现与签名；省略号表示其余成员未知，不补全。

```mermaid
classDiagram
    class MonoBehaviour
    class IDisposable
    class IPreprocessShaders
    class IAudioBackend

    class StarfallGame {
        <<sealed partial MonoBehaviour>>
        +Configure(HuntActor[] cast, HuntEffects feedback, HuntHud ui, …) void
    }
    class HuntActor {
        <<sealed MonoBehaviour>>
        +ReviewPose
    }
    class Motion {
        <<internal struct · 与 HuntActor 同文件，嵌套关系未知>>
        +Motion(AnimationClip clip, float sampleSeconds)
    }
    class HuntHud {
        <<sealed partial MonoBehaviour>>
        +HuntFrame Frame
        +bool OverUi
        +BindSkin(Font font, Sprite[] art) void
        +BindCareerOrder(int[] ids, string[] titles) void
    }
    class HuntEffects {
        <<sealed MonoBehaviour>>
    }
    class HuntObstruction {
        <<internal sealed>>
        ~Update(HuntUnit actor, Camera camera, Vector3 chest, float dt) void
        +Dispose() void
    }
    class Surface {
        <<private sealed · 与 HuntObstruction 同文件，嵌套关系未知>>
    }
    class HuntUnit {
        <<internal sealed partial>>
        ~readonly StarfallGame.Sequence Sequence
        ~readonly Dictionary~int,float~ Cooldowns
        ~readonly Dictionary~int,float~ LastUse
    }
    class HuntAtlas {
        <<sealed partial>>
    }
    class HuntProgress {
        <<sealed>>
        +int Need
        +int Health
        +int Power
    }
    class HeroAdvancement {
        <<sealed>>
        +List~Amount~ Materials
    }
    class StarfallVariants {
        <<sealed IPreprocessShaders>>
        +OnProcessShader(Shader, ShaderSnippetData, IList~ShaderCompilerData~) void
    }
    class ISoundBank {
        <<interface>>
    }
    class HitListener {
        <<delegate>>
    }

    StarfallGame --|> MonoBehaviour
    HuntActor --|> MonoBehaviour
    HuntHud --|> MonoBehaviour
    HuntEffects --|> MonoBehaviour
    HuntObstruction ..|> IDisposable
    StarfallVariants ..|> IPreprocessShaders
    ISoundBank --|> IAudioBackend
    StarfallGame ..> HuntActor : Configure 已知参数
    StarfallGame ..> HuntEffects : Configure 已知参数
    StarfallGame ..> HuntHud : Configure 已知参数
    HuntUnit ..> StarfallGame : 字段类型 StarfallGame.Sequence
    HuntObstruction ..> HuntUnit : Update 参数
    HeroAdvancement ..> Amount : Materials 元素类型（所有权未验证）
```

说明：图中只画与已证实继承/实现、参数和字段关系相关的成员子集；未画出的已证实成员见下文，未在证据中出现的成员未知。图中 `~` 表示 `internal`。`StarfallGame.Configure` 的完整签名已由 Phase5 证实为 9 参数 `Configure(HuntActor[] cast, HuntEffects feedback, HuntHud ui, NavMeshData[] maps, Camera cameraRig, Shader groundShader, TextAsset settings, UniversalRenderPipelineAsset pipeline, VolumeProfile[] volumes)`（`StarfallGame.cs:80-82`）；图中省略号只是原声明摘录形式。`Motion`、`Surface`、`Burst` 等仅证明同文件声明，不当作宿主类型的嵌套成员。

- `StarfallGame` 为 `sealed partial class`，分布在 `StarfallGame.cs` 及 `ArtProbe/CareerProbe/Careers/Combat/Controls/Events/Mage/Presentation/Probe/Reaction/Shadow/Spawns/Stance/Status/Summons/Theatre/Timeline/Trace/Triggers/Warning` 等 partial 文件。`Controls.cs` 声明私有枚举 `Panel { None, Menu, Forge, Dialogue, Blessing, Defeat, Victory, Home, Transfer, Contract }`（嵌套归属未明示）；`Timeline.cs` 声明 `internal sealed class Sequence`（被 `HuntUnit` 以 `StarfallGame.Sequence` 引用），并给出 `public readonly List<Strike> GroundCues = new List<Strike>();` 与 `public readonly Dictionary<string, Mask> Groups = new Dictionary<string, Mask>();` 两处字段声明（宿主类型未由摘要标明，`Mask` 声明未提供）；`Status.cs` 声明 `internal sealed class Status`（嵌套关系未在证据中明示）；`Warning.cs` 声明 `internal struct Strike`；`Reaction.cs` 声明 `public delegate void HitListener(Transform source, Transform victim, int groupId, int amount)`；`Summons.cs` 声明 `internal sealed partial class HuntUnit`。其余 partial 成员、方法与调用关系未提供。
- `HuntAtlas` 为 `sealed partial class`，由 `HuntAtlas.cs`、`HuntAtlas.Careers.cs`、`HuntAtlas.Spawns.cs`、`HuntAtlas.Stats.cs`、`HuntAtlas.Timeline.cs` 共同声明；证据列出 `Career`、`SkillGroup`、`SkillSlot`、`Region`、`Resident`、`Foe`、`SpawnArea`（含 `Contains(Vector3 point)`）、`MonsterOrigin`、`StatLine`（struct）、`StatPoint`、`StatBase`、`Brain`、`Template`、`Bound` 等声明。`HuntMarks.Warning` 签名中出现 `HuntAtlas.Area`，但证据未提供 `Area` 声明行，类型归属细节待查正文。`HuntAtlas.Read(TextAsset)` 已见方法体节选（`HuntAtlas.cs:74-99`，见 1.3/2）；其余数据来源、序列化字段与完整生命周期未证实。
- `HuntHud` 为 `sealed partial class : MonoBehaviour`；`HuntFrame` 为 `public sealed class`；同文件另有 `HuntLabel`（struct）以及 `HuntFrame` 的 `public readonly List<HuntLabel> Labels = new List<HuntLabel>(48);` 字段（二者嵌套关系未知）。`HuntMarks`、`HuntMarkers`、`HuntPanels`、`HuntSkin` 均为 `internal sealed class`，仅为声明，无基类证据；下文 `HuntMarks.Draw`/`Warning`、`HuntPanels.Sync` 及 `HuntSkin` 的 `internal static readonly Vector2` 字段 `TopLeft`/`Top`/`Bottom` 等成员见证据，但不足以画完整依赖图。
- `HuntEffects` 为 `sealed MonoBehaviour`，同文件另有 `public interface ISoundBank : IAudioBackend`、`public sealed class Burst`（含构造 `Burst(Transform[] instances, float duration, string cue, float interval)`）；`ISoundBank`、`Burst` 是否嵌套于 `HuntEffects` 及 `Burst` 与 `HuntEffects` 关系未证实。`ISoundBank` 继承名为 `IAudioBackend` 的接口；是否与 `game-audio` 的 `IAudioBackend` 为同一类型待源码确认；实现方、调用时机与资源归还未证实。
- `HuntObstruction` 为 `internal sealed class : IDisposable`，同文件有 `private sealed class Surface`（嵌套关系未证实）；`internal void Update(HuntUnit actor, Camera camera, Vector3 chest, float dt)`、`public void Dispose()` 为已见签名；构造/初始化、`Surface` 所有权与 `Dispose` 清理范围未证实。
- `HeroAdvancement.cs` 同文件声明 `HeroAdvancement`、`Amount`、`Companion`；`public List<Amount> Materials = new List<Amount>();` 仅证明字段元素类型为 `Amount`，不证明聚合/所有权；`HuntProgress` 含对 `Career`、`Atlas`、`Levels`、`Forge`、`Relic` 的表达式（字段/属性定义未提供）；`HuntUnit.cs` 声明 `internal readonly StarfallGame.Sequence Sequence`、`internal readonly Dictionary<int, float> Cooldowns`、`internal readonly Dictionary<int, float> LastUse`。同文件类型是否嵌套、数据来源与序列化契约未证实。
- 静态工具：`HeroImpact`、`RoleImpulse` 为 `internal static class`。`internal static bool HeroImpact.TryResolve(string path, out Vector3 velocity, out float duration, out AnimationCurve curve)` 签名完整可见；`internal static bool RoleImpulse.TryResolve(string path, out Vector3 velocity,` 行尾截断，其余参数未知。解析格式与调用方未证实。
- 编辑器：`StarfallSetup`（`PlayGame()`、`Play()`、`Verify()` 声明；`PlayGame() => Play();` 表明 `PlayGame()` 直接调用 `Play()`）、`HeroAppearanceSetup`（`Create`、`CreateMentor`、`CreateShadow`）、`HuntCastSetup`（`Create`、`BindTimeline`）、`HuntEffectsSetup`（`Create`、`BindTimeline`）、`HuntHudSetup`（`Bind` 重载）均为静态类；`StarfallVariants` 实现 `IPreprocessShaders`。`Play()`、`Verify()` 的内部行为，以及场景/资源写入方式和成功标准未提供，其他编辑器方法的实际行为未提供。
- `HuntActor` 为 `sealed MonoBehaviour`，同文件含 `internal struct Motion`（构造函数 `Motion(AnimationClip clip, float sampleSeconds)`）与 `ReviewPose` 属性（返回类型 `(string clip, float seconds, float mix)`，表达式在 `timelineState == null ?` 处截断）；`Motion` 是否嵌套于 `HuntActor` 未证实。

#### 1.2.1 Phase5 节选证实的核心对象关系

```mermaid
classDiagram
    class StarfallGame
    class HuntUnit
    class HuntActor
    class HuntEffects
    class HuntHud
    class HuntMarks
    class HuntObstruction
    class StarsArtParitySession
    class HuntAtlas
    class StarfallGameSequence

    StarfallGame --> HuntAtlas : Start 调用 HuntAtlas.Read
    StarfallGame "1" --> "*" HuntUnit : roster/live；Start 创建与 Seat/FillField
    StarfallGame --> HuntUnit : hero/swordActor/boss/target 引用
    StarfallGame --> HuntEffects : Configure 保存 effects；Enter/RunFrame/OnDestroy 调用
    StarfallGame --> HuntHud : Configure 保存 hud；Command/Toast/Float/Damage/Show
    StarfallGame --> HuntMarks : Start 创建 marks；OnDestroy Release
    StarfallGame --> StarsArtParitySession : Start 创建 art；Enter ApplyProfile
    StarfallGame --> HuntObstruction : OnDestroy/Enter 调用 Dispose
    HuntUnit *-- StarfallGameSequence : readonly Sequence 字段
    HuntUnit --> HuntActor : 构造保存 Actor；Root=actor.transform
    HuntUnit ..> HuntAtlas : Seat 写入 Data=HuntAtlas.Foe、Source=HuntAtlas.Point
```

图中 `StarfallGameSequence` 表示 `StarfallGame.Sequence`。已选证据只证明这些声明、字段/赋值和调用，不证明完整所有权、资源归还或所有 partial 成员关系：

- `StarfallGame` 构造/持有：`roster` 在 `Start` 中按 `Capacity` 与 `actors` 装入 `new HuntUnit(id, actors[slot++])`，`hero = roster[0]`、`swordActor = hero`（`StarfallGame.cs:106-115`）；`live` 由 `Seat` 添加、`Enter`/`NextWave` 清理（`StarfallGame.cs:199-204,338,391-395`）；`atlas = HuntAtlas.Read(expedition)`（`StarfallGame.cs:101`）；`marks = new HuntMarks(sigil)`（105）；`art = new StarsArtParitySession(view, isolatedPipeline)`（120）。
- 交互对象：`Configure` 将 `cast/feedback/ui/maps/view/sigil/settings/pipeline/volumes` 存入字段（`StarfallGame.cs:80-93`）；后文调用 `hud.Command`（`StarfallGame.Controls.cs:70-71`）、`hud.Toast/Float/Damage`（如 `StarfallGame.cs:409,432`、`StarfallGame.Combat.cs:577,588`）、`effects.Clear`（`StarfallGame.cs:197`）、`effects.Portal`（`StarfallGame.cs:371-372`）、`effects.Play`（`StarfallGame.Controls.cs:531`）、`effects.TimelineFx`（`StarfallGame.Timeline.cs:458`）、`effects.CancelTimeline`（`StarfallGame.Timeline.cs:129`）、`effects.StopAudio`（`StarfallGame.cs:140`）、`art.Settings`/`art.ApplyProfile`（`StarfallGame.cs:120-124,227-228`）。
- `HuntUnit`：构造保存 `Actor` 与 `Root = actor.transform`（`HuntUnit.cs:93-98`）；`Sequence`/`Cooldowns`/`LastUse` 字段（`HuntUnit.cs:12-14`）；`Seat` 为 `u.Data` 赋 `HuntAtlas.Foe`、为 `u.Source` 赋 `HuntAtlas.Point` 并调用 `atlas.EnemyStats`（`StarfallGame.cs:302-312`）。
- 未证实：`Capacity`/`roster`/`live` 的完整字段声明与容量由谁提供、`HuntUnit.Data/Source` 的完整属性定义及空值契约、所有部分类/嵌套归属、表现与 UI 内部依赖。

### 1.3 关键运行流程（Phase5 节选方法体）

Phase5 只提供选定片段；以下仅画片段直接证实的调用、状态变化和失败分支，不补全被截断或未提供的逻辑。

#### 1.3.1 配置、启动、切图与销毁

```mermaid
flowchart TD
    C["Configure(cast, feedback, ui, maps, cameraRig, groundShader, settings, pipeline, volumes)<br/>仅保存字段引用<br/>StarfallGame.cs:80-93"] --> S["Start()<br/>检查 AppMain.Instance.Resources<br/>HuntAtlas.Read(expedition)<br/>创建 roster/HuntUnit、marks、StarsArtParitySession<br/>StarfallGame.cs:95-126"]
    S -->|"Resources == null"| SX["throw InvalidOperationException<br/>UnityAppEntry 必须先初始化<br/>StarfallGame.cs:97-100"]
    S -->|"配置缺失/结构错误/场景不符/怪物无效"| AX["HuntAtlas.Read 抛出 InvalidOperationException<br/>HuntAtlas.cs:74-99"]
    S --> T["Travel(0) → StartCoroutine(Enter(0))<br/>StarfallGame.cs:172-175"]
    T --> E["Enter(to) 节选<br/>obstruction.Dispose; loaded=false; 回收 drops<br/>EndBattle; effects.Clear; shake.Clear; 停用 live; Save<br/>移除 nav; 卸载旧 mapScene; 设置 zone/arrivalLevel<br/>加载地图场景并 SetActiveScene<br/>art.ApplyProfile; art.Settings.Player; 添加 NavMesh<br/>StarfallGame.cs:177-230"]
    E -->|"地图未加载或 SetActiveScene 失败"| EX["throw InvalidOperationException<br/>地图加载失败 + path<br/>StarfallGame.cs:223-226"]
    D["OnDestroy()（独立 Unity 生命周期回调，非 Enter 调用）<br/>obstruction.Dispose → ReleasePause → CloseEventLog<br/>nav.Remove → marks?.Release → effects.StopAudio → ReleaseRenderer<br/>StarfallGame.cs:128-143"]
```

- 启动链：`Configure` 的 9 参数完整签名和赋值体见 `StarfallGame.cs:80-93`；`Start` 在 `AppMain.Instance.Resources == null` 时抛「UnityAppEntry 必须先初始化」（97-100），随后读取 `HuntAtlas`、设置 `Application.targetFrameRate = 90`、`Frame.Camera = view`、创建 `HuntMarks`（101-105），按 `Capacity` 从 `actors[slot++]` 建 `HuntUnit` 并加入 `roster`（106-113），设置 `hero`/`swordActor`（114-115），依次 `BeginProbe()`/`BeginEventLog()`/`PrepareCareers()`（116-118），保存 `initialPipeline = QualitySettings.renderPipeline`（119），创建 `StarsArtParitySession(view, isolatedPipeline)` 并设置 `EnableLegacyBloom`/`EnableGenshin`/`Player`（120-124），最后 `Travel(0)`（125）。上述子方法体未全部提供。
- `HuntAtlas.Read(TextAsset)`（`HuntAtlas.cs:74-99`）：`source` 为空抛「缺少远征配置 Expedition.json」；`JsonUtility.FromJson<HuntAtlas>`；要求 `maps.Length == 3`、`heroSkills.Length == 4`、`anchors.Length == 3`、`waves.Length == 3`、`bosses.Length >= 2`、`experience.Length > 0`，否则抛「远征配置结构不完整」；`maps[i].scene` 必须等于 `StarfallGame.Maps[i]`，否则抛「地图与已装配场景不一致」；`IndexPrograms()` 后建立 `Lookup`，`foe.hp <= 0 || foe.speed <= 0 || foe.brain.ActiveSkills.Length == 0` 抛「怪物模板无效」。99 行之后未提供。
- 切图：`Travel` 只 `StartCoroutine(Enter(to))`（`StarfallGame.cs:172-175`）；`Enter` 选段（177-230）完成清理、`Save()`、卸载旧 `mapScene`/`Resources.UnloadUnusedAssets()`、按 `Folder + atlas.maps[to].scene + ".unity"` 走 `LoadEditorScene`（存在时）或 `SceneManager.LoadSceneAsync(..., Additive)`、`GetSceneByPath`、`SetActiveScene` 检查并抛「地图加载失败」，随后 `art.ApplyProfile(profiles[to], atlas.maps[to].scene)`、`art.Settings.Player = hero.Root`、`nav = NavMesh.AddNavMeshData(navigation[to])`、`origin = Origins[to]`。230 行之后及 `Save`/`EndBattle`/`Collect` 等体未提供；抛错后的回滚未提供。
- 销毁：`OnDestroy` 选段（128-143）按序调用 `obstruction.Dispose()`、`ReleasePause()`、`CloseEventLog()`、`nav.Remove()`（`nav.valid` 时）、`marks?.Release()`、`effects.StopAudio()`（`effects` 非空时）、`ReleaseRenderer()`；这些被调用方法的体未提供。`OnApplicationQuit` 仅有声明行（145）。

#### 1.3.2 输入、战斗、刷怪与时间轴

```mermaid
flowchart TD
    U["Update() 节选<br/>StarfallGame.Controls.cs:51-100"] -->|"probing 超时"| TO["Record('TIMEOUT ...') → End(false)"]
    U -->|"!loaded"| UR["return"]
    U -->|"Editor probing 且 review>=0"| ROST["TickRoster(); return"]
    U -->|"非 probing"| INP["读 hud.Command 并清零<br/>CareerInput(command)<br/>panel==None 时鼠标/键盘输入<br/>AdjustExpeditionCamera / SelectUnderCursor"]
    INP --> ACT["移动、交互、技能等后续逻辑未在节选内"]
    L["LateUpdate() 节选<br/>StarfallGame.cs:525-569"] --> LC["!loaded 返回；boss framing/center<br/>Cinemachine.Utility.Damper.Damp<br/>effects.ChargeFocus → cameraReturn"]
    UC["UpdateCombat() 节选<br/>StarfallGame.Combat.cs:321-380"] -->|"zone==0"| SH["StepShots(dt) 并返回"]
    UC -->|"zone!=0"| SP["TickSpawns(dt) → SleepDistantActors / WakeDefenders / NextWave"]
    SP --> NW["NextWave()<br/>清 live[1..]; wave++; 补 hp<br/>wave > waves.Length 时 Seat 首领<br/>否则 Seat 波次成员/精英(staged)<br/>StarfallGame.cs:389-433"]
    NW --> SEAT["Seat(...)<br/>从 roster 找空闲席位；设置 Data/IsBoss/Source/数值<br/>source==null 且 !staged → Spawn<br/>否则挂起 PendingYaw/Home/MaxHp<br/>无席位 throw 演员池容量不足<br/>StarfallGame.cs:292-342"]
    SEAT --> FAIL["HuntAtlas.Read / PrepareSpawns / Seat / FinishWave 的异常分支<br/>见 1.3.1 与 2"]
    ET["EnemyTurn() 节选<br/>StarfallGame.Combat.cs:415-475"] --> SU["StepUnit(u, dt)"]
    ET -->|"Sequence.Program != null"| STEP["StepTimeline(u.Sequence, dt)<br/>StarfallGame.Timeline.cs:223-265,297-301"]
    ET -->|"无 Program"| AI["僵直/条件停止；Boss 半血 Rage<br/>区外/超家 Returning；脱战回位<br/>索敌 Angry；未愤怒时闲置/漫游<br/>其余分支截断"]
    STL["StartTimeline(u, p, aim) 节选<br/>StarfallGame.Timeline.cs:101-118"] --> SET["SetProgram 重置 Sequence 字段/集合<br/>OpenAction(seq)<br/>StarfallGame.Timeline.cs:68-99"]
    STL -->|"EntryCD"| CD["Cooldowns[SkillCDKey] = clock + CD*0.001<br/>记录 cooldown 事件"]
    STL --> STEP
    STEP -->|"RunFrame(seq, stage, remaining)<br/>StarfallGame.Timeline.cs:299"| RF["RunFrame 节选（416-460）：阶段日志、近目标朝向<br/>Cross 触发动画与 Fx；effects.TimelineFx<br/>:488 调用 RunDelayed(seq)"]
    RF -->|"RunDelayed(seq)<br/>StarfallGame.Timeline.cs:488"| RD["RunDelayed(seq)：倒序执行到期 Later → Execute<br/>StarfallGame.Timeline.cs:403-414"]
    STOP["StopTimeline(u, cancel)<br/>StarfallGame.Timeline.cs:120-138"] -->|"cancel 且 Program 非空"| CT["effects.CancelTimeline(u.Root, seq.Serial)"]
    STOP --> ENDT["Program 非空 → u.Actor.EndTimeline()<br/>清 Program/Clip/Cast"]
    HURT["Hurt(u, node)<br/>StarfallGame.Combat.cs:568-590"] --> DMG["amount = Attack → ResolveCritical<br/>乘 (1 - ModifierRate(hero, 3056))<br/>InterceptDamage；0 → 吸收提示并返回<br/>否则扣 hp、HitResolved、ReactToHit<br/>hud.Damage；无相机提示时 LocalImpact"]
    FW["FinishWave() 节选<br/>StarfallGame.Controls.cs:520-544"] -->|"wave==4 且 boss 为空或存活"| FEX["throw InvalidOperationException<br/>守门人尚未击败"]
    FW -->|"wave==4 且已击败"| VIC["progress.Clear/Save/effects.Play<br/>Show(Panel.Victory, ...)"]
    FW -->|"wave<4"| BL["随机 3 个祝福 → Show(Panel.Blessing, ...)"]
```

- 刷怪与场景：`Spawn(id, x, z, direction=180)` 只转发 `Seat(id, Ground(...), direction, null)`（`StarfallGame.cs:287-290`）；`FillField` 设置 portal 后遍历 `atlas.field` 调用 `Seat(..., source: p)`（367-387）；`PrepareSpawns`（`StarfallGame.Spawns.cs:54-108`）清空状态，zone 0 或 Editor probing `review>=0` 提前返回，校验 `atlas.spawn.maps` 缺失/长度/等级不符时抛「地图出生数据缺失或顺序不符，请重新导出 Expedition.json」，zone 1 建立 `chaseAreas`，zone 2 以 `map.Circle(3)` 采样最多 9 点检查 `NavMesh.SamplePosition`、圆内、`NavMesh.CalculatePath` 完整，否则抛「副本入口区域无法从出生点抵达」。`TickSpawns`（110-154）：zone 2 在 `wave == 0` 且玩家进入 `dungeonEntry` 时 `NextWave()` 并 `WakeDefenders(dt)`；非 zone 2 分支以 `wakeDelay = 0.1f` 批处理、`SleepDistantActors` 休眠远处满足条件的单位、唤醒 `WakeBatch` 内单位（`UpdateCombat` 在 zone 0 提前返回，只从 zone 1/2 到达此处）；`WakeDefenders` 与 `SleepDistantActors` 见 `StarfallGame.Spawns.cs:18-47`。`NextWave`（`StarfallGame.cs:389-433`）清 `live` 索引 1 起单位、`wave++`、回复 `progress.Health/3` 上限，`wave > atlas.waves.Length` 时轮换 `atlas.bosses[progress.Clears % ...]` 并 `Seat(..., true)`，否则按 `atlas.waves[wave-1]` 摆位/精英。`Seat` 找不到 `roster` 空闲席位时抛「演员池容量不足」（`StarfallGame.cs:341`）。
- `UpdateCombat` 节选（`StarfallGame.Combat.cs:321-380`）：zone 0 只 `StepShots(dt)` 返回；否则 `TickSpawns`、脱战 6 秒后每 0.5 秒回 12 血（上限 `progress.Health`）、掉落 0.54 秒后近 4.7 米或 9 秒自动 `Collect`、`ExpireSummons`、`StepShots`、Boss 近身推离、遍历敌人处理死亡隐藏与 `CanRespawn` 重生（含 probing trace/Capture）；380 行之后未提供。
- `EnemyTurn` 节选（`StarfallGame.Combat.cs:415-475`）：先 `StepUnit`；若 `u.Sequence.Program != null` 则 `StepTimeline` 并返回；否则处理僵直/停止条件、Boss 半血 `Rage` 与提示、`OutsideChaseArea`/回家、`Returning` 到家重置、`Angry` 索敌条件、未愤怒时距离/漫游判断；后续分支截断。
- 时间轴：`SetProgram`（`StarfallGame.Timeline.cs:68-99`）写 `SpawnFrame/Program/Owner/Body/Aim/Origin/Heading/Projectile`，清空/重置 flags、计时、集合，设置 `Points["InputCoord"]=aim`、`Points["OldPos"]=seq.Origin`，调用 `OpenAction(seq)`，可选 trace（`OpenAction` 体未提供）。`StartTimeline`（101-118）`SetProgram(..., false)`、若首阶段 `IsEntryCD` 则写 `u.Cooldowns[p.config.SkillCDKey] = clock + p.config.CD * .001f` 并记日志、设置 `u.Aim`/`u.Cast = p.Normals[0].Duration / 1000f`、`u.Actor.Move(false)`、`NewHero && u == hero` 时 `OnCareerCast(s)`、`StepTimeline(s, 0)`。`StopTimeline`（120-138）记录 `interrupt`/`complete`、取消时 `effects.CancelTimeline(u.Root, seq.Serial)`、`u.Actor.EndTimeline()`、清 `Program/Clip/Cast`。`StepTimeline` 节选（223-265）只含 `Continue` 收招补按分支、`Advance` 阶段推进与 `Finished` 条件、`duration = Max(1, stage.Duration)` 与 `step = Min(remaining, duration - seq.Local)` 开头；补充节选（297-301）显示 `:299` 调用 `RunFrame(seq, stage, remaining)`。`RunFrame` 节选（416-460）只含阶段日志、英雄近目标朝向、动画 `Cross` 设置 `seq.Clip` 与 `effects.TimelineFx`，并在 `:488` 调用 `RunDelayed(seq)`（不是 `StepTimeline` 直接调用）；`Cross`（398-401）为 `ms > s.Prior && ms <= s.Local`；`RunDelayed`（403-414）倒序执行到期 `Later` 并 `Execute`（`Execute` 体未提供）。未提供完整技能/状态/触发与所有收招/多阶段逻辑。
- `Hurt`（`StarfallGame.Combat.cs:568-590`）：`amount = u.Attack`，`ResolveCritical`、乘 `(1 - ModifierRate(hero, 3056))`、`InterceptDamage`；为 0 时显示「吸收」并返回；否则扣 `hp`、`HitResolved?.Invoke(u.Root, hero.Root, node.BaseEffect.GroupID, amount)`、`hitsTaken++`、更新 `damageTime`/`chain`、`hp > 0` 时 `ReactToHit`、`hud.Damage`，若无相机提示则 `LocalImpact`。方法内注释说明无原服伤害组公式时使用该等级攻击原值。
- `Update` 节选（`StarfallGame.Controls.cs:51-100`）：`probing` 超过 `circuit ? 2100 : 600` 秒墙钟时 `Record("TIMEOUT ...")` 并 `End(false)`；`!loaded` 返回；Editor `probing && review >= 0` 时 `TickRoster()` 返回；读取并清零 `hud.Command`，非 probing 且 `CareerInput` 命中则返回；`panel == Panel.None` 时处理滚轮/中键 `AdjustExpeditionCamera`（受 `hud.OverUi` 限制）、WASD、左键 `SelectUnderCursor` 和快捷键映射（Esc、B、H、N、Y、V/T、G/F、Tab、Space；方向键映射未在 51-100 行节选中出现）。100 行之后未提供。
- `FinishWave`（`StarfallGame.Controls.cs:520-544`）：先 `EndBattle()`；`wave == 4` 时若 `boss == null || boss.Alive` 抛「守门人尚未击败」，否则 `progress.Clear`/`Save`/`effects.Play` 并 `Show(Panel.Victory, ...)`；`wave < 4` 时随机生成 3 个祝福索引并 `Show(Panel.Blessing, ...)`（`Gifts`、`Show` 等体未提供）。
- `LateUpdate` 节选（`StarfallGame.cs:525-569`）：`!loaded` 返回；计算 Boss/观摩取景与 `bossFraming`、`focus`（Editor 分支 `KeepHeroVisible`/`reviewReady`）、`effects.ChargeFocus` 与 `cameraReturn`，使用 `Cinemachine.Utility.Damper.Damp`；569 行之后镜头姿态应用等未提供。以上均不是完整战斗状态机、技能全集或场景装配证明。

### 1.4 本地单人、原服与未来框架的边界

- **实际是本地单人试玩**：`Docs/Starfall/phase5.md:1-3` 写明「星落远征 · 单人试玩」「本机单人冒险，城里其他人物是 NPC」；正式入口读取本地正式档（`Docs/Starfall/phase5-evidence.md:5-9`），演示/测试使用隔离档（`Docs/Starfall/phase5.md:13-14`），角色进度分别本地保存；中途退出不会恢复当前副本场面（`Docs/Starfall/phase5.md:19`）。`StarfallGame` 自行管理单位池/时间轴/切图/相机/面板等。
- **不是原服逻辑**：`Docs/Starfall/phase5-evidence.md:31-33` 明确列出原服缺口与本地裁决：50000 无完整有效波次、50201 服务端选招决策缺失、客户端 Area 3 原为增益圈此处被用作启动条件、进本只有主角、波次/首领轮换/巡猎要求是本地编排；没有原服最终防御/暴击率/仇恨/任务/掉落公式；旧剑士与怪物缺失伤害组暂按一次基础攻击、4420102 Victim 缺结算数据不伪造反伤；未满蓄力各档、状态叠层、本机锻造/祝福等仍有近似。`Hurt` 源码注释同样写明无服务器怪物伤害组公式时使用该等级攻击原值（`StarfallGame.Combat.cs:568-573`）。因此不能把本地单人行为称为原服一致。
- **不代表未来框架/网络接入**：当前实现为 Windows 功能模块中的 `StarfallGame`（MonoBehaviour），直接调用 `SceneManager`、NavMesh、自身相机/输入/表现逻辑；仅在 `Start` 检查 `AppMain.Instance.Resources` 非空（`StarfallGame.cs:97-100`）。已选正文未见 `ResourceManager`/Addressables 加载归还、TCP 状态同步、HybridCLR 或多人启动链；项目未来网络/热更新仍为 TODO。不能据此声称已接入未来框架（也不能据此断言以后不会接入）。

### 1.5 兼容层边界：会话恢复、渲染器 marker/pass 与遗留限制

- **会话生命周期（已证实调用，未证实恢复实现）**：`StarfallGame.Start` 保存 `initialPipeline = QualitySettings.renderPipeline`（`StarfallGame.cs:119`），构造 `new StarsArtParitySession(view, isolatedPipeline)`（120），设置 `EnableLegacyBloom/EnableGenshin/Player`（122-124）；每次切图调用 `art.ApplyProfile(profiles[to], atlas.maps[to].scene)` 并重设 `art.Settings.Player`（227-228）；`OnDestroy` 最后调用 `ReleaseRenderer()`（142）。`StarsArtParitySession` 仅有声明证据：`ctor(Camera, UniversalRenderPipelineAsset)`、`ApplyProfile(VolumeProfile, string)`、`Dispose()`（旧 windows-evidence 引 `StarsArtParitySession.cs:10,28,69,128`）。`ReleaseRenderer()`、`Dispose()`、`ReleasePause()`、`OnApplicationQuit` 方法体均未提供，**不能声称会话恢复/管线还原已由正文验证**。历史报告 `Docs/Starfall/phase5-evidence.md:7` 称退出清理和管线恢复见 `manual5-cleardown.txt`（附件未读）。**更早 Phase4 历史证据**（独立旧证据，非 Phase5 当前运行）：`Docs/Starfall/phase4.md:13` 记录「三个入口经 Unity Editor 菜单实际打开。正式入口从 Starfall.unity 进入主城，probe 为 false，时间倍率 1，使用 Expedition Camera 和隔离的 StarfallParityPipeline。退出后返回 SampleScene，URP-HighFidelity 和原时间倍率已恢复。观摩截图为 2500001 的 10304，画面进度为2393 /5766 ms。」
- **渲染器 marker、RendererFeature 与 pass 分开看**：旧 windows-evidence 只有声明：`StarsArtParityRendererFeature : ScriptableRendererFeature`（`Create`、`AddRenderPasses`，另有 `CopyPass` 构造行）、`StarsCustomShadowRendererFeature : ScriptableRendererFeature`（`Create`、`AddRenderPasses`、私有 `LegacyShadowPass : CustomShadowCasterPass`）、`StarsLegacyPostPass : ScriptableRenderPass, IDisposable`（构造、`Setup`、`OnCameraSetup`）、`StarsArtParityCamera`（`FilmA`/`FilmB` 字段）、`StarsUrpQualityAdapter.SetSoftShadows`、`StarsUrpShadowTextureAdapter.AllocateTemporary`、`StarsArtParityAssetBuilder.Create`。这些方法体未提供，故**无法验证**渲染器标记/识别方式、特征创建与 pass 注册条件/顺序、阴影/后处理回退，以及它们与 `StarsArtParitySession`/`ReleaseRenderer` 的协作；不能把声明当作已证实的恢复路径。`Docs/Starfall/phase5.md:15` 只说明「Rebuild Entry Scene、创建独立渲染器」是编辑器维护工具，试玩无需重建或修改渲染器。
- **遗留限制**：相机方面，原客户端依据见 `Docs/Starfall/camera5.md:5-17`（例如原表 `IsCameraRotate` 为 true，`:16`）；原组件 `CurDistance` 序列化为 12 见 `Docs/Starfall/camera5.md:21`；本地实现固定三图方向、中键切档、换图重置、滚轮按实际距离（`Docs/Starfall/camera5.md:19-23`）；未接入完整 Brain、过场混合和原服镜头事件；保留单机首领双人取景、遮挡只对匹配 `CartoonChar_4` 皮肤使用临时半透材质，仍可能被武器/普通怪/特效遮挡；旧观摩与画质比对工具保留各自取景参数。玩法方面，`Docs/Starfall/phase5.md:26-30` 记录枪炮 31 缺少天赋 31050 对应完整程序、不向玩家开放；`Docs/Starfall/phase5-evidence.md:31-33` 记录原服公式/决策缺失和本机近似（见 1.4）；`Docs/Starfall/phase5.md:19` 记录中途退出不恢复当前副本。
- **历史报告不要混同当前验证**：`Starfall-ArtParity-Integration.md` 标题为「Starfall 画质对齐：源码证据与独立适配方案（待编译/视觉验收）」（仅标题，正文未读），仍是待验证历史材料；`final-validation-summary.md` 标题「Stars art migration: current verification」正文未读，不能引用为 Starfall 本轮通过。`Docs/Starfall/phase5-evidence.md` 是 Phase5 稳定快照历史报告，其范围/限制详见第 4 节；本轮未做新的编译或画面验收。

## 2. 接口契约（Phase5 节选已证实部分）

| 项目 | 已证实输入/行为/输出 | 证据与限制 |
| --- | --- | --- |
| 依赖注入 `Configure` | 9 参数：`HuntActor[] cast, HuntEffects feedback, HuntHud ui, NavMeshData[] maps, Camera cameraRig, Shader groundShader, TextAsset settings, UniversalRenderPipelineAsset pipeline, VolumeProfile[] volumes`；方法体仅把参数存入字段 `actors/effects/hud/navigation/view/sigil/expedition/isolatedPipeline/profiles` | `StarfallGame.cs:80-93`；未见非空/长度检查；调用者、调用时机及数组/对象所有权未提供 |
| 启动前提 | `Start` 若 `AppMain.Instance.Resources == null` 抛 `InvalidOperationException("UnityAppEntry 必须先初始化")` | `StarfallGame.cs:95-100`；`UnityAppEntry` 初始化方与线程/时序未提供 |
| 配置输入 | `HuntAtlas.Read(TextAsset source)` 解析 JSON 并校验结构/场景/怪物，返回 `HuntAtlas`；失败抛 `InvalidOperationException`（缺失配置/结构不完整/地图与已装配场景不一致/怪物模板无效） | `HuntAtlas.cs:74-99`；`source.text` 对应资产、完整字段及 99 行之后未提供 |
| 单位创建/重置 | `HuntUnit(int id, HuntActor actor)` 保存 `Id/Actor/Root=actor.transform`；`Spawn(Vector3 position, int health, float facing)` 设 `Active=true`、重置 `Sleeping/Angry/Returning/Rage=false`、`Stun/Cast/RespawnAt/Death/Repath=0`、`Started=false`，清空 `Cooldowns/LastUse`，重置 `Barrier/MoveLeft/TurnLeft=0` 与 `Corners=null`，定位旋转、激活对象并调用 `Actor.Move(false)` | `HuntUnit.cs:93-116`；无效参数、已激活单位重复 `Spawn` 行为未验证；`Spawn` 返回 `void` |
| 池/波次/入口 | `Spawn(...)` 转发 `Seat(...)`；`Seat` 返回 `HuntUnit`，无空闲席位抛 `InvalidOperationException("演员池容量不足 " + id)`；`FillField` 生成野外点；`NextWave` 清场、增波、补血、Boss/波次/精英落位；`PrepareSpawns`/`TickSpawns`/`WakeDefenders`/`SleepDistantActors` 管理刷怪与休眠唤醒 | `StarfallGame.cs:287-342,367-387,389-433`；`StarfallGame.Spawns.cs:18-154`；`Capacity/roster/live` 定义、`WakeBatch` 值、完整状态与异常回滚未提供 |
| 更新/输入 | `Update` 处理 probing 超时、未加载返回、Editor probing `review>=0` 的 `TickRoster`、读取并清零 `hud.Command`、`CareerInput`、非 probing 的面板/滚轮/中键/WASD/左键/快捷键映射与 `AdjustExpeditionCamera` | `StarfallGame.Controls.cs:51-100`；100 行后输入消费与状态变更未提供；均为 Unity 回调/协程路径，无多线程/异步证据 |
| 时间轴 | `StartTimeline`/`SetProgram` 重置并启动序列、入口冷却、`Actor.Move(false)`、可选 `OnCareerCast`；`StopTimeline` 记录完成/中断、取消时 `effects.CancelTimeline`、`Actor.EndTimeline`、清状态；`StepTimeline`（`:299`）→`RunFrame`（`:488`）→`RunDelayed`，配合 `Cross` 推进阶段、触发动画/特效/延迟任务 | `StarfallGame.Timeline.cs:68-138,223-265,297-301,398-460`；多处截断，`OpenAction/Execute/FinishStageEffects` 等体未提供；不是全部技能与完整事件契约 |
| 战斗/伤害 | `UpdateCombat` 分支、回血/掉落/召唤/推离/重生；`EnemyTurn` 推进时间轴或部分 AI 分支；`Hurt` 暴击/修正/拦截/吸收/扣血/`HitResolved` 事件/受击反应/HUD 反馈 | `StarfallGame.Combat.cs:321-380,415-475,568-590`；多处截断；无原服公式（1.4）；完整伤害/状态/仇恨公式未提供 |
| 切图/清理 | `Travel`→`Enter` 协程；`Enter` 清理、`Save`、卸载旧场景、加载/激活地图、应用画质档与 `NavMesh`；失败抛「地图加载失败」；`OnDestroy` 按序释放 `obstruction`、暂停、事件日志、`nav`、`marks`、停止音频、`ReleaseRenderer` | `StarfallGame.cs:128-143,172-230`；`Enter` 230 行后及各释放方法体未提供；异常回滚和资源所有权未验证 |
| 结算 | `FinishWave`：`EndBattle`；第 4 波要求 `boss != null && !boss.Alive` 否则抛「守门人尚未击败」；胜利清进度/存档/特效/面板，否则生成 3 个祝福面板 | `StarfallGame.Controls.cs:520-544`；`Show/Gifts/progress.Clear` 等体未提供 |
| 兼容 | 会话创建、画质设置、按地图 `ApplyProfile`、`OnDestroy` 调用 `ReleaseRenderer` | `StarfallGame.cs:119-124,227-228,142`；恢复、pass、marker 见 1.5，未验证 |

- **输出与错误通道**：主要通过修改自身/单位/UI/场景/进度状态以及调用 `effects`/`hud` 产生效果，方法多为 `void`；`Seat`/`Spawn` 使用或返回 `HuntUnit`，`HuntAtlas.Read` 返回 `HuntAtlas`；错误使用 `InvalidOperationException`，另有 `Debug.Log`、`Trace`、事件日志、`hud.Toast/Float/Damage` 与面板。无统一结果码、取消令牌或回滚事务证据。
- **生命周期边界**：`Configure` 只存引用；`Start` 之前是否必须先 `Configure` 由调用方保证（未见校验）；`Start` 内 `Travel(0)` 启动协程；`Update`/`LateUpdate` 在 `!loaded` 时返回；`OnDestroy` 为上述清理顺序。`Awake`/`OnEnable`/`OnDisable`/`OnApplicationQuit` 完整体未提供。`StarsArtParitySession` 的创建/销毁同样只证实调用点。
- **声明级遗留**：`HuntActor.ReviewPose`（元组返回，表达式截断）、`HuntHud.OverUi`/`BindSkin`/`BindCareerOrder`/`SetCharge`/`HeroBar`、`HuntObstruction.Update`/`Dispose`、`Burst(Transform[], float, string, float)`、`HeroImpact.TryResolve(string, out Vector3, out float, out AnimationCurve)`、`RoleImpulse.TryResolve(string, out Vector3, …)`（截断）、`ISoundBank : IAudioBackend`（类型同一性未确认）及编辑器静态方法仍只有声明细节，不能当作行为契约。
- **未验证**：线程/时序竞争、空值与越界处理（除已见抛出分支）、重复调用/重入、数组与字符串所有权、失败回滚、资源归还（`Release`/`Dispose`/池）、持久化与序列化格式、`Save` 写入内容与失败行为、兼容层恢复/渲染实现。不得据此当作已确认稳定契约。

## 3. 扩展方式（基于已证实链路；完整步骤仍待补）

- **先守住配置校验契约**：`HuntAtlas.Read` 固定校验 maps/heroSkills/anchors/waves/bosses/experience 数量、三图 scene 必须等于 `StarfallGame.Maps[i]`、怪物 hp/speed/ActiveSkills 非空（`HuntAtlas.cs:74-99`）；`PrepareSpawns` 要求 `atlas.spawn.maps` 与 `atlas.maps` 同长同等级，否则抛异常（`StarfallGame.Spawns.cs:70-74`）；zone 2 要求入口圆可在 NavMesh 从出生点到达（`StarfallGame.Spawns.cs:88-107`）。改地图/职业/怪物/刷怪前须先在 Windows 核对 `Expedition.json` 真实 schema 与这些固定约束，不能绕过校验。
- **按职责定位**：玩法/状态/切图/面板入口集中在 `StarfallGame.*` partial（`Start`/`Enter`/`Seat`/`NextWave`/`UpdateCombat`/`EnemyTurn`/`Hurt`/`FinishWave`/`Update`/`LateUpdate` 等已见）；单位状态与重置在 `HuntUnit.cs`（`Sequence`/`Cooldowns`/`LastUse`，`Spawn` 重置字段）；刷怪与休眠/唤醒在 `StarfallGame.Spawns.cs`；时间轴入口为 `StartTimeline`→`SetProgram`/`StepTimeline`（已见直接调用），`StopTimeline` 结束/打断；`StepTimeline`（`:299`）调用 `RunFrame`，`RunFrame`（`:488`）调用 `RunDelayed`，`RunDelayed` 执行到期 `Execute`（`StepTimeline` 不直接调用 `RunDelayed`）。新增或修改技能应沿用既有 `Program/Stage/Sequence` 配置与 `effects.TimelineFx`，不要绕过时间轴/冷却；未提供完整事件/阶段表，修改前需补读。
- **表现/UI**：已证实 `StarfallGame` 通过 `effects`（`Clear/Portal/Play/TimelineFx/CancelTimeline/StopAudio` 等）和 `hud`（`Command/Toast/Float/Damage`、`Frame`、面板）交互；`HuntActor` 经 `Move/EndTimeline` 接入时间轴；`HuntObstruction` 经 `Update/Dispose` 接入。具体资源加载/释放、动画内部与 UI 绑定仍未提供，扩展前须在 Windows 核实所有权与生命周期。
- **兼容/管线**：改动渲染或画质时必须分别核实会话（`StarsArtParitySession`）恢复、`ReleaseRenderer`/`ReleasePause`、渲染器特征与 pass（`StarsArtParityRendererFeature`/`StarsCustomShadowRendererFeature`/`StarsLegacyPostPass` 等）正文；目前只能看到声明和 `StarfallGame` 调用点，不能据声明直接改管线或假定恢复已正确。
- **编辑器与资产**：`StarfallSetup.PlayGame() => Play()` 已证实；其余编辑器入口与生成工具只有声明，资产写入路径/GUID/场景引用未知。新增或调整资源须保留 `.meta`/GUID、不手改序列化引用，并核对 Addressables（当前未见实际调用）；`Docs/Starfall/phase5.md:15` 所列「Rebuild Entry Scene / 创建独立渲染器」是维护工具，普通试玩不依赖重建。完整可操作步骤需在 Windows 读全 `StarfallGame.*`、editor setup 和真实资产后再补。

## 4. 测试与证据（历史报告与静态证据，非本轮运行）

| 证据块 | 内容 | 源版本/范围 | 状态 |
| --- | --- | --- | --- |
| 原声明/asmdef/文档标题 | 类型声明、asmdef、文档标题 | Windows HEAD `08d90f7`（2027-01-01） | 静态证据；无正文/运行 |
| Phase5 实际方法体节选 | `StarfallGame.cs:80-230,287-342,367-433,525-569`；`StarfallGame.Spawns.cs:18-154`；`StarfallGame.Timeline.cs:68-138,223-265,398-460`；`StarfallGame.Combat.cs:321-380,415-475,568-590`；`StarfallGame.Controls.cs:51-100,520-544`；`HuntAtlas.cs:74-99`；`HuntUnit.cs:93-116` | Windows Phase5 稳定快照 2027-01-01（各文件 SHA256 见证据） | 静态选段；多处按行截断，非完整源码，非运行 |
| Phase5 历史报告节选 | `Docs/Starfall/phase5-evidence.md:1-45`、`Docs/Starfall/phase5.md:1-30`、`Docs/Starfall/camera5.md:1-26` | 同上历史快照 | 历史报告；非全文，非本轮复跑 |
| 编译/EditMode/PlayMode/Player | 无本轮新运行；`testPaths` 为空、`Docs/Starfall/module-tests.md` 仅见标题 | — | 未验证，不可作本轮通过 |
| 视觉/性能/GUID/资产 | 仅历史报告数字；无本轮画面、性能或资源检查 | — | 未验证 |

- 历史报告范围（`Docs/Starfall/phase5-evidence.md:5-9`）：Unity 2022.3.42f1c1 / URP 14.0.12；正式入口用 `EditorApplication.ExecuteMenuItem` 打开 `Starfall/Play Game`，检查真实菜单及下游 UI/游戏/相机调用（`probing=false`、`tracking=false`、`timeScale=1`，读取 `Project3D.Starfall.v1`，初始 1846 生命/27 攻击，滚轮/中键相机距离 10/12/3/14、俯角 43°/41°、FOV 45、裁剪面 0.3/1000）。报告明确：没有模拟物理键鼠，也没有真人在正式存档手动打完 15–30 分钟；完整路线与逐招回归均为同 Editor 内隔离档、静音、原时间 1× 的脚本操作，测试角色与正式游装分开存档。
- 三章无补发巡猎（`Docs/Starfall/phase5-evidence.md:11-27`）：1156.1 秒（19 分 16 秒）是**较早快照**历史记录（103 杀、103 掉落、471 次施放、3 次通关、3 次锻造、26 级；第二章 t=704.2 倒地；控制器未主动闪避，节奏/难度不能外推真人）。报告说明数值/委托/基本镜头/分批刷新接入后先跑三章，后续改良受击、相机、拐点、HUD，分项回归用改良版但**未重复跑整轮**。不能宣称最终版本已完整重测全路线。
- 寻路卡点：该次三章运行中第二章在三角拐点停约一分钟，t=471.6 通过普通 `Control` 补过一帧侧移约 0.087 米，未跳过战斗/注入进度；之后增加可走方向探测，`nav5.txt` 对 9 号图实景闲置实体另建路径状态，从原卡点用 `Route`/`Walk` 前进 888 步到目标 0.35 米内，测试后还原闲置实体；最终渊行者回归走到 9/30。这是定向复测，不是全路线重跑。
- 性能/画面（较早快照，`Docs/Starfall/phase5-evidence.md:27`）：87,582 帧，帧时长 P95 20 ms、P99 38 ms；869 次完整施放、116 次中断、10,927 个调度检查点、最大偏差 70.34 ms；计划时点为原计划、执行落到帧上，不能承诺亚帧精度。双人取景 10,159 帧中 28 帧越界、50 帧触及边距；密集怪群、短距离位移与爆发特效仍可能遮住主角。以上均为历史报告数字，本轮未复测。
- 逐招范围（`Docs/Starfall/phase5-evidence.md:35-45`）：报告称三职业共 49 个主动程序均有按键记录及 `begin/motion/complete` 事件；三支职业演示用隔离档成长到 18/28/36 级并转职以覆盖招式，报告自述不能替代自然成长。表列：Career Replays 20 渊行者 11/11、完整/中断 44/7；VerifyPunch 游装 19/19、111/7；VerifyWard 牧夜 19/19、119/3；Skill Theatre 噬 10304 为指定重放 2/4。不能外推为全部技能/全部怪物组合或真人体感均已覆盖；枪炮 31 按 `Docs/Starfall/phase5.md:26` 缺少天赋 31050 完整程序，不向玩家开放。
- 局部适配与近似（`Docs/Starfall/phase5-evidence.md:31-33`）：见 1.4 与 1.5；原服最终防御/暴击/仇恨/任务/掉落公式缺失，50000 完整波次与 50201 服务端决策缺失，波次/首领/巡猎条件为本地编排或近似；旧剑士/怪物缺失伤害组按一次基础攻击、4420102 缺结算数据、未满蓄力/状态叠层/本机锻造祝福仍有近似。
- 历史报告所引附件（`manual5.txt`、`manual5-cleardown.txt`、`Patrol/**`、`nav5.txt`、`scene5.md`、`stats5.md`、`progress5.txt` 等）仅见引用，未提供正文。本轮未运行 Unity、编译、测试、Mermaid 渲染或网络/资产检查；Mac 无法访问 Windows 工作区。

## 5. 缺口、限制与下一步

缺口：

1. **完整源码缺失**：仅有 Phase5 选段；`StarfallGame` 的许多 partial（`ArtProbe/CareerProbe/Careers/Events/Mage/Presentation/Probe/Reaction/Shadow/Stance/Status/Summons/Theatre/Trace/Triggers/Warning` 等）、`Enter` 230 行后、`Update` 100 行后、`LateUpdate` 569 行后、`StepTimeline`/`RunFrame`/`EnemyTurn`/`UpdateCombat` 截断部分、`OpenAction/Execute/FinishStageEffects`、`ReleaseRenderer/ReleasePause/CloseEventLog/Save/EndBattle/Collect`、`HuntAtlas` 其余 partial 与 `HuntActor/HuntHud/HuntEffects/HuntObstruction`、编辑器 setup 方法体均未提供；无法补齐完整 UML、全部状态机和可操作扩展步骤。
2. **资产与配置缺失**：`Expedition.json` 实际路径/内容、`Assets/Game/Config/Starfall` 是否存在（旧证据 `[not found]`）、Prefab/场景/`.meta` GUID/Addressables 条目、`Assets/Game/StarfallAudio/**` 与 `Assets/Game/Content/Modules/Starfall/**` 内容均未检查。
3. **Unity/编译/运行未验证**：本轮与 Mac 无新运行；Phase5 历史报告不是本轮复跑，且 19m16s 三章记录属于较早快照，之后只做定向回归，未声明最终全路线重测；无完整技能/怪物组合、真人体感、画面或性能新证据。
4. **兼容层实现未验证**：`StarsArtParitySession.Dispose`/会话恢复、`ReleaseRenderer`/`ReleasePause`、渲染器 marker 与 `StarsArtParityRendererFeature`/`StarsCustomShadowRendererFeature`/`StarsLegacyPostPass` 的创建/注册/回退体未提供；历史 `manual5-cleardown.txt` 未读，`Starfall-ArtParity-Integration.md` 标题仍标「待编译/视觉验收」，`final-validation-summary.md` 仅标题。
5. **失败/所有权契约未验证**：除已见抛出分支外，异常时回滚、空值/重复调用/重入、数组与 `Actor`/`Hud`/`Effects`/地图资源所有权与归还、`Save` 持久化失败、线程/时序边界未知。
6. **测试与原始证据缺失**：无 Starfall 专属 testPaths 或可运行测试；历史日志/附件（`manual5*`、`Patrol/**`、`nav5.txt` 等）未提供；`module-tests.md` 仅标题。
7. **集成/跨端未完全确认**：已确认本地单人实现，非原服、非已接入未来框架；`AppMain.Instance.Resources` 检查之外，`ResourceManager`/Addressables、AnimancerPro、Editor 工具、场景装配和完整启动链仍待源码/运行确认。Windows 快照为活跃未冻结，Mac 无代码/资产/完整文档；Phase4 与 Phase5 历史报告不能混为当前验证。

下一步（需 Windows 侧执行，先只读核实）：

1. 读取完整相关源码（所有 `StarfallGame.*`、`HuntUnit.cs`、`HuntAtlas*.cs`、`Combat/Spawns/Timeline/Controls`、`Cast/Effects/UI/HuntObstruction`、Editor setup 与兼容层 `StarsArtParity*`），补全关系图、生命周期、失败清理与扩展步骤。
2. 检查实际资产/场景/Prefab/配置/GUID/Addressables 与 `Configure` 调用方，确认资源所有权、启动链和场景装配。
3. 取得历史报告所引原始日志（含 `manual5-cleardown.txt`）；在确认未被占用的 Windows Unity 环境对当前最终代码做一次新的编译/运行验收（按授权范围复跑完整路线与必要逐招回归），并把源版本、入口、断言、结果写入证据表。
4. 明确最终版本状态与兼容层恢复/渲染 pass 结论后，再移除对应的「未验证」标注；在此之前不得以本页声称完整验收通过。
