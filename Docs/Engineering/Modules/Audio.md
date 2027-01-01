# Audio 模块（game-audio）

> 状态：`legacy`（索引见 [MODULES.json](../MODULES.json)）；负责人：待指定；基线：Mac 源码 `08d90f7`（本次只读核对，未改源码、未运行测试或 Unity）；Mermaid 仅人工静态核对，未实际预览/渲染。

## 1. 设计（先图）

### 1.1 总体架构与边界

```mermaid
flowchart LR
    Caller["业务调用方<br/>（当前仓库无生产调用方）"] --> Player["AudioPlayer"]
    Player --> Backend["IAudioBackend"]
    Backend --> UnityBackend["UnityAudioBackend"]
    UnityBackend -->|"resolveClip(Cue)"| Clip["AudioClip<br/>调用方预加载并持有"]
    UnityBackend -->|"每次 Play 新建"| Voice["UnityAudioVoice<br/>MonoBehaviour / IAudioPlayback"]
    Voice --> Source["AudioSource<br/>2D、非循环、独立实例"]
    Player -.-> Handle["AudioHandle<br/>不透明停止能力"]
    Handle -.->|"只校验签发者后委托"| Voice
```

当前真实链路只有 Unity 预加载 2D 一次性播放。`IAudioBackend` 是替换后端的接口，但仓库中除 `UnityAudioBackend` 外没有其他实现；Wwise 在仓库内仅见文档记录，隔离候选与替身测试无入库源码/测试路径，未接入，`Assets` 未见 Wwise 类型（见 [Wwise 已核对与缺口](../../Audio/wwise-integration.md#已核对与缺口)）。

### 1.2 实际类关系

```mermaid
classDiagram
    class AudioPlayStatus {
        <<enumeration>>
        InvalidRequest
        Started
        UnknownCue
        Unavailable
        Unsupported
    }
    class AudioRequest {
        <<readonly struct>>
        +string Cue
        +string Emitter
        +AudioRequest(string cue, string emitter)
    }
    class IAudioPlayback {
        <<interface>>
        +TryStop() bool
    }
    class IAudioBackend {
        <<interface>>
        +Play(AudioRequest request, out IAudioPlayback stoppable) AudioPlayStatus
    }
    class AudioHandle {
        <<readonly struct>>
        -AudioPlayer owner
        -IAudioPlayback playback
        +bool CanStop
        ~AudioHandle(AudioPlayer owner, IAudioPlayback playback)
        ~TryStop(AudioPlayer requester) bool
    }
    class AudioPlayer {
        <<sealed>>
        -IAudioBackend backend
        +AudioPlayer(IAudioBackend backend)
        +Play(AudioRequest request, out AudioHandle handle) AudioPlayStatus
        +Stop(AudioHandle handle) bool
    }
    class UnityAudioBackend {
        <<sealed>>
        -Transform voiceRoot
        -Func~string, AudioClip~ resolveClip
        +UnityAudioBackend(Transform voiceRoot, Func~string, AudioClip~ resolveClip)
        +Play(AudioRequest request, out IAudioPlayback stoppable) AudioPlayStatus
    }
    class UnityAudioVoice {
        <<internal sealed>>
        -AudioSource source
        -bool active
        ~StartPlayback(AudioClip clip) bool
        -TryStop() bool
        -Update() void
        -OnDisable() void
        -Release() void
    }
    class MonoBehaviour
    class AudioSource
    class Transform
    class AudioClip

    AudioPlayer --> IAudioBackend : backend
    AudioPlayer ..> AudioRequest : 参数
    AudioPlayer ..> AudioHandle : out 签发
    AudioPlayer ..> AudioPlayStatus : 返回
    AudioHandle --> AudioPlayer : owner 校验
    AudioHandle --> IAudioPlayback : playback
    IAudioBackend <|.. UnityAudioBackend
    IAudioPlayback <|.. UnityAudioVoice
    MonoBehaviour <|-- UnityAudioVoice
    IAudioBackend ..> AudioRequest : 参数
    IAudioBackend ..> IAudioPlayback : out stoppable
    IAudioBackend ..> AudioPlayStatus : 返回
    UnityAudioBackend --> Transform : voiceRoot
    UnityAudioBackend ..> AudioClip : resolveClip 返回
    UnityAudioBackend ..> UnityAudioVoice : new / StartPlayback
    UnityAudioVoice --> AudioSource : source
    UnityAudioVoice ..> AudioSource : GetComponent 获取
```

说明：`AudioPlayer`、`UnityAudioBackend` 为 `public sealed class`，`UnityAudioVoice` 为 `internal sealed class : MonoBehaviour, IAudioPlayback`；`Update`/`OnDisable` 是 Unity 消息，由 `MonoBehaviour` 调用。`[AddComponentMenu("")]`、`[RequireComponent(typeof(AudioSource))]` 是 `UnityAudioVoice` 的类型特性，不画成 UML 关系；它依赖的 `AudioSource` 来自字段 `source` 与 `StartPlayback` 中的 `GetComponent<AudioSource>()`。`AudioRequest` 构造的 `emitter` 默认值为 `null`；`AudioHandle.CanStop => playback != null`，`AudioHandle.TryStop(AudioPlayer)` 为 `internal`；`UnityAudioVoice.TryStop` 为显式接口实现 `bool IAudioPlayback.TryStop()`，图中按私有方法标注。

### 1.3 播放、停止与释放流程

```mermaid
flowchart TD
    P0["AudioPlayer.Play(request, out handle)"] --> P1{"Cue 空白，或 Emitter 非 null 且空白?"}
    P1 -->|"是"| PE["返回 InvalidRequest<br/>handle = default"]
    P1 -->|"否"| B0["UnityAudioBackend.Play"]
    B0 --> B1{"Emitter 非 null?"}
    B1 -->|"是"| BE1["返回 Unsupported"]
    B1 -->|"否"| B2{"voiceRoot 可用、未 pause、sampleRate > 0?"}
    B2 -->|"否"| BE2["返回 Unavailable"]
    B2 -->|"是"| B3{"resolveClip(Cue) 非 null?"}
    B3 -->|"否"| BE3["返回 UnknownCue"]
    B3 -->|"是"| B4{"clip.loadState == Loaded?"}
    B4 -->|"否"| BE4["返回 Unavailable"]
    B4 -->|"是"| B5["voiceRoot 下新建 Audio Voice<br/>UnityAudioVoice.StartPlayback(clip)"]
    B5 --> B6{"source.isPlaying?"}
    B6 -->|"否"| B7["Release() 销毁语音<br/>返回 Unavailable"]
    B6 -->|"是"| B8["返回 Started<br/>stoppable = voice"]
    B8 --> H{"status == Started<br/>且 playback 非 null?"}
    H -->|"是"| H1["handle = new AudioHandle(this, playback)"]
    H -->|"否：Started 但不可停"| H2["handle 保持 default"]
    BE1 --> R["除 Started 外 handle 为 default"]
```

```mermaid
flowchart TD
    S0["AudioPlayer.Stop(handle)"] --> S1{"owner 是当前 AudioPlayer<br/>且 playback 非 null?"}
    S1 -->|"否：default 或跨播放器"| SF["返回 false"]
    S1 -->|"是"| V0["UnityAudioVoice.TryStop()"]
    V0 --> V1{"this == null 或 !active 或<br/>(!source.isPlaying && !AudioListener.pause)?"}
    V1 -->|"是"| VF["返回 false；不改变状态"]
    V1 -->|"否"| R0["Release()"]
    U0["Update: active && !AudioListener.pause && !source.isPlaying"] --> R0
    D0["OnDisable: active"] --> R0
    R0 --> R1["active = false<br/>source.Stop(); source.clip = null<br/>Destroy(gameObject)"]
    R1 --> R2["之后 Stop 返回 false<br/>CanStop 仍保持签发时的 true"]
```

## 2. 导航与职责

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `game-audio`（`status: legacy`） |
| 源码目录 | `Assets/Game/Runtime/Features/Audio/`：[AudioPlayer.cs](../../../Assets/Game/Runtime/Features/Audio/AudioPlayer.cs)、[UnityAudioBackend.cs](../../../Assets/Game/Runtime/Features/Audio/UnityAudioBackend.cs)、[UnityAudioVoice.cs](../../../Assets/Game/Runtime/Features/Audio/UnityAudioVoice.cs) |
| 程序集 | 无独立 asmdef，编入 [LGame.Game.asmdef](../../../Assets/Game/Runtime/LGame.Game.asmdef)（`LGame.Game`）；模块源码仅用 `System` 与 `UnityEngine`，未引用框架或 Editor |
| 配置/资源 | 无配置 JSON、Prefab、场景或 Addressables 序列化引用；三个脚本各有 Unity `.meta` 与 GUID（脚本必需元数据）；由调用方提供 `voiceRoot`（Transform）与 `Func<string, AudioClip>` 映射，Clip 由调用方预加载并持有，本模块不加载、不卸载 |
| 直接依赖 | `MODULES.json` 的 `dependencies` 为 `[]`；外部依赖 `UnityEngine` 音频 API |
| 现有文档 | [需求](../../Audio/audio-player-requirements.md)（已确认项与 [待确认](../../Audio/audio-player-requirements.md#待确认)）、[设计提案](../../Audio/audio-player-design.md)（[边界与取舍](../../Audio/audio-player-design.md#边界与取舍)、[接入和验收](../../Audio/audio-player-design.md#接入和验收)、[Stars 仅作核实](../../Audio/audio-player-design.md#stars-仅作核实)）、[Wwise 集成](../../Audio/wwise-integration.md)（[已核对与缺口](../../Audio/wwise-integration.md#已核对与缺口)、[解除阻塞与定向验收](../../Audio/wwise-integration.md#解除阻塞与定向验收)）、[Verification](../../Audio/Verification/README.md) |
| 测试入口 | 仓库内无模块专属测试路径（`testPaths: []`）；验证文件在 `Docs/Audio/Verification/`，非项目测试程序集，未运行（见第 6 节） |

| 类型 | 当前职责 |
| --- | --- |
| `AudioPlayer` | 校验通用请求（空白 Cue/空白 Emitter 拦截）、委托后端、仅在 `Started && playback != null` 时签发句柄、校验停止句柄属于本播放器。 |
| `AudioRequest` / `AudioPlayStatus` | 逻辑键 `Cue` 与可选 `Emitter`；统一状态：`InvalidRequest`、`Started`、`UnknownCue`、`Unavailable`、`Unsupported`。 |
| `AudioHandle` | 不透明停止能力；`CanStop` 仅表示已签发停止能力，不表示声音仍活跃；不持有 Unity 对象或资源所有权。 |
| `IAudioBackend` / `IAudioPlayback` | 后端契约：将预期失败翻译为状态，自行清理引擎回调/token；可停播放返回独立实例，不可停返回 `null`。 |
| `UnityAudioBackend` | 校验 `Emitter`、根节点/设备条件、Clip 存在且已加载；每次播放新建子物体与 `UnityAudioVoice`；持有 `voiceRoot` 引用与映射委托，不持有 Clip 生命周期。 |
| `UnityAudioVoice` | 单个 2D 非循环 `AudioSource` 的播放/停止/自然结束/禁用清理；`Release()` 清空 clip 并销毁自身 GameObject。 |

## 3. 接口契约、生命周期与失败路径

- **输入校验**：`AudioPlayer.Play` 对空白 `Cue` 或非 `null` 且空白的 `Emitter` 返回 `InvalidRequest`，不调用后端；非空 `Emitter` 到 `UnityAudioBackend` 返回 `Unsupported`。`AudioPlayer` 构造时 `backend` 为 `null` 抛 `ArgumentNullException`；`UnityAudioBackend` 构造时 `voiceRoot`/`resolveClip` 为 `null` 抛 `ArgumentNullException`。
- **Unity 失败映射**：根节点不可用（含已销毁的 Unity 对象）、`AudioListener.pause`、输出 `sampleRate <= 0`、Clip 未处于 `Loaded`、`StartPlayback` 未开始播放均返回 `Unavailable`；映射回调返回 `null` 返回 `UnknownCue`。除 `Started` 外 `handle` 为 `default`。
- **句柄与停止所有权**：`AudioHandle` 只接受同一 `AudioPlayer` 停止；跨播放器、`default`、重复停止返回 `false`。`CanStop` 只反映签发能力，自然结束、主动停止或对象销毁后仍为 `true`；过期句柄依靠 `TryStop` 返回 `false` 防护，不靠 `CanStop`。
- **资源与释放**：每次成功播放创建一个名为 `Audio Voice` 的子物体与独立 `AudioSource`；`Stop` 成功、自然结束（`Update` 检测）、`OnDisable` 或开始失败都会调用 `Release()`，停止 AudioSource、清空 `clip` 并销毁子物体。`AudioClip` 归调用方持有（探针中由探针 `Destroy(clip)`）。
- **丢失/过期路径**：句柄可能比 Unity 对象或所属场景存活更久；`UnityAudioVoice.TryStop` 先判断 `this == null`，已销毁时返回 `false` 而不抛异常。自然结束或已停止时 `active = false`，再次停止返回 `false`。
- **暂停路径**：`AudioListener.pause` 时后端拒绝新播放；暂停期间 `Update` 不释放语音，`TryStop` 仍可释放当前活跃语音；`OnDisable` 对活跃语音直接释放。
- **失败/异常边界**：`resolveClip` 或播放中抛出异常未被 `AudioPlayer`/`UnityAudioBackend` 捕获；`IAudioBackend.Play` 的契约要求实现方将预期 SDK 失败翻译为状态并自行清理引擎回调/token，但当前 Unity 实现直接使用 Unity API。源码无线程检查或同步；Unity API 调用需主线程，当前契约未写明。
- **当前能力边界**：无 3D/位置/跟随、发出者失效策略、异步等待/取消、自然完成回调、混音/分组、对象池或全局停止接口。`Emitter` 仅被校验，Unity 后端明确不支持。

## 4. 缺失契约设计（待确认，不是当前实现）

| 缺口 | 需要确定的契约 | 现有依据 |
| --- | --- | --- |
| 逻辑键与后端映射配置 | `Cue` 到 Unity Clip 的配置资产/维护流程，以及未来到 Wwise Event/Bank 的独立映射；当前只有构造注入的 `Func<string, AudioClip>`。 | [需求待确认](../../Audio/audio-player-requirements.md#待确认)、[设计边界与取舍](../../Audio/audio-player-design.md#边界与取舍) |
| 异步就绪与取消 | 是否允许等待 Clip/Bank 加载、等待中的取消语义、同步 `Play` 是否只表示立即开始或立即失败。 | [需求待确认](../../Audio/audio-player-requirements.md#待确认)、[设计边界与取舍](../../Audio/audio-player-design.md#边界与取舍) |
| 自然完成与生命周期通知 | 业务是否需收到自然完成、场景/上下文销毁时的停止策略、是否有全局清理；当前仅 `IAudioPlayback.TryStop` 的布尔返回。 | [需求待确认](../../Audio/audio-player-requirements.md#待确认)、[设计边界与取舍](../../Audio/audio-player-design.md#边界与取舍) |
| 发声者与 3D | `Emitter` 的数据契约、3D/固定点/跟随能力、发声者失效时停止/保持/交业务决定；Unity 当前返回 `Unsupported`。 | [需求待确认](../../Audio/audio-player-requirements.md#待确认)、[设计边界与取舍](../../Audio/audio-player-design.md#边界与取舍) |
| 失败与并发契约 | 后端异常、映射异常、非主线程调用、Unity 对象销毁时返回状态的可观察承诺；是否增加 `CanStop` 之外的活跃状态。 | 当前源码（无异常包装、无状态属性） |
| Wwise 第二后端 | SDK/Integration、Bank/媒体部署与真实 PlayMode 验收；仓库内仅见文档记录隔离候选与替身测试，无入库源码/测试路径；未接入，`Assets` 未见 Wwise 类型，[隔离候选](../../Audio/wwise-integration.md)不能视为已接入。 | [Wwise 已核对与缺口](../../Audio/wwise-integration.md#已核对与缺口)、[解除阻塞与定向验收](../../Audio/wwise-integration.md#解除阻塞与定向验收) |

## 5. 扩展方式（可操作示例）

示例：新增一个独立的 `IAudioBackend` 实现，不改业务调用接口。

1. 在 `Assets/Game/Runtime/Features/Audio/` 新增实现文件（命名空间 `LGame.Game.Audio`，随 `LGame.Game` 编译，无需新 asmdef；新增 Assets 脚本必须带 Unity 生成的 `.meta`/GUID，不手改现有脚本 GUID）。实现 `AudioPlayStatus Play(AudioRequest request, out IAudioPlayback stoppable)`：将预期失败翻译为统一状态，按单次播放返回独立 `IAudioPlayback`，不可停止时返回 `null`；`TryStop` 只作用于该次仍活跃播放并保持幂等。若引入第三方 SDK 而需改程序集引用，具体文件是 [Assets/Game/Runtime/LGame.Game.asmdef](../../../Assets/Game/Runtime/LGame.Game.asmdef)（归属 `game-bootstrap` 的 `sourcePaths`），引用变化影响整个 `LGame.Game` 程序集而非仅 Audio 目录；`Runtime` 程序集仍不得引用 `UnityEditor`，改该文件前需确认归属与授权。
2. 在装配/调用方注入新后端：`new AudioPlayer(new YourBackend(...))`，或替换 `UnityAudioBackend(voiceRoot, resolveClip)` 的映射。当前仓库没有生产装配点，接入 `Bootstrap`/场景前需另开授权；不新增模块依赖、配置 JSON、Prefab 或 Addressables 条目（新增脚本会产生新的 `.meta`/GUID），不修改 `AudioPlayer` 既有校验与句柄规则。
3. 验收最小真实链路：`AudioPlayer.Play -> 后端 Play -> handle -> Stop`，覆盖正常开始、无效请求、未知 Cue、后端不可用、不支持、跨播放器/重复停止/自然结束后的过期句柄；Unity 后端需在隔离 PlayMode 验证实际 `AudioSource` 独立播放、停止与对象回收（按 [Verification](../../Audio/Verification/README.md) 的隔离步骤，不复制探针到主工程 `Assets`）。记录源版本、环境与真实结果，未运行前不报通过。

## 6. 测试与证据

| 场景 | 入口/断言 | 源版本与环境 | 证据 | 状态 |
| --- | --- | --- | --- | --- |
| C# 契约（托管替身） | [ContractTests/Program.cs](../../Audio/Verification/ContractTests/Program.cs)：`Stoppable`/`FireAndForget` 替身，覆盖请求校验、可停/不可停、跨播放器、重复停止、未知 Cue、不可用。 | 历史记录未注明当前 `08d90f7`；[设计提案](../../Audio/audio-player-design.md#接入和验收)称 19 项断言。 | 当前目录只见 `Program.cs`，未见 `.csproj`；README 的 `dotnet run --project Docs/Audio/Verification/ContractTests` 缺少项目文件依据。 | 未运行；历史记录，不证明当前 |
| Unity PlayMode 探针 | [AudioProbe.cs](../../Audio/Verification/PlayMode/AudioProbe.cs) + [AudioProbeEntry.cs](../../Audio/Verification/PlayMode/AudioProbeEntry.cs)：实际 `AudioSource` 同键双播、独立停止、自然完成与销毁。 | [Verification](../../Audio/Verification/README.md) 声称 11 项引擎状态通过（Unity `2022.3.62f3c1` 隔离空项目），仅记录入口与结论，无原始日志/源版本；非主工程测试。 | 探针位于 `Docs/Audio/Verification/PlayMode/`，不在 `Assets/Game/Tests`，`MODULES.json` 无 `testPaths`。 | 未运行；历史记录不证明当前 `08d90f7` |
| Wwise | 文档记录的隔离候选与自写 SDK 替身 14 项测试（无入库源码/测试路径，未接入）。 | [Wwise 集成](../../Audio/wwise-integration.md#已核对与缺口) 记录无可用 Launcher/SDK/Bank，未编译真实 SDK。 | 当前 `Assets` 未见 Wwise 源码/类型；无仓库内可执行测试路径。 | 未接入；历史记录不可当当前 |
| 静态核对 | 本次只读源码、文档与索引；Mermaid 仅人工静态核对，未实际预览/渲染。 | Mac 源码 `08d90f7`；未运行 Unity、PlayMode、Player 或任何测试命令。 | 本文件及引用源码行号。 | 静态核对完成 |

## 7. 已知限制与下一步

- **当前限制**：仅 Unity 预加载 2D 一次性播放；无生产调用方、无装配接入；无模块专属项目测试；无 3D、异步等待/取消、完成通知、配置资产或全局清理；每次播放分配新 GameObject；`CanStop` 不表示活跃状态；异常契约与线程契约未定义。
- **未验证项**：当前 `08d90f7` 未重新编译或运行 Unity/EditMode/PlayMode/Player；无真实 Bundle/Player、人耳试听、性能或 GC 数据；Wwise 真实 SDK、Bank 与媒体均未验证。
- **下一步（建议，未批准实施）**：先由项目确认第 4 节缺失契约，补齐可执行测试入口（含构建文件或项目测试程序集）并运行最小真实调用链；再按任务授权决定是否接入装配或继续 Wwise 隔离验证。
