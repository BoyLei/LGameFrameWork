# 通用音频中间层：设计提案

```mermaid
flowchart LR
    B[技能事件 / UI / 场景业务] -->|统一 Play / Stop| P[AudioPlayer 中间层]
    P --> I[IAudioBackend]
    C[运行上下文装配] -->|注入一个适配器| P
    I -. 后续 .-> W[Wwise 适配器]
    I -. 首接 .-> U[Unity 原生适配器]
    W --> WE[Wwise Event / SoundBank]
    U --> UE[Unity AudioSource / AudioClip]
```

```mermaid
classDiagram
class AudioPlayer {
    -IAudioBackend backend
    +AudioPlayStatus Play(AudioRequest request, out AudioHandle handle)
    +bool Stop(AudioHandle handle)
}
class AudioRequest {
    +string Cue
    +string Emitter
}
class AudioHandle {
    -AudioPlayer owner
    -IAudioPlayback playback
    +bool CanStop
}
class IAudioBackend {
    <<interface>>
    +AudioPlayStatus Play(AudioRequest request, out IAudioPlayback stoppable)
}
class IAudioPlayback {
    <<interface>>
    +bool TryStop()
}
class WwiseAudioBackend {
    -WwiseCueBindings bindings
    +AudioPlayStatus Play(AudioRequest request, out IAudioPlayback stoppable)
}
class UnityAudioBackend {
    -Transform voiceRoot
    -Func~string, AudioClip~ resolveClip
    +AudioPlayStatus Play(AudioRequest request, out IAudioPlayback stoppable)
}
AudioPlayer --> "1" IAudioBackend : injected
AudioPlayer ..> AudioRequest
AudioPlayer ..> AudioHandle : issues and stops
AudioHandle --> "0..1" IAudioPlayback : stop capability
IAudioBackend <|.. WwiseAudioBackend
IAudioBackend <|.. UnityAudioBackend
```

```mermaid
flowchart TD
    A[业务提交音频逻辑键] --> B{请求有效?}
    B -->|否| C[返回无效请求]
    B -->|是| D[已注入的适配器解析逻辑键并尝试播放]
    D -->|失败| E[返回统一失败状态]
    D -->|成功| F[返回已开始；可单次停止时签发句柄]
    F -->|业务请求停止| G{句柄属于该播放器?}
    G -->|是| H[适配器仅停止该次仍活跃的播放]
    G -->|否| I[不执行停止]
    F -->|自然完成| J[适配器回收资源并使停止能力失效]
```

## 边界与取舍

- **业务接口**：提交强类型请求和逻辑键，如 `combat.swing`；需要主动停止时才保存不透明句柄。播放结果区分已开始、无效请求、未知键、后端不可用和不支持的能力。两次播放同一键，应能分别处理。句柄能停不等于仍在播放。
- **中间层**：校验通用请求、归一化结果、限制只能用签发播放器的句柄停止。由运行上下文装配一个播放器，不查 SessionManager 或静态全局。接口不预留一套通用的混音、暂停或插件扩展参数。
- **适配器**：解析独立映射、执行播放和结束清理。Wwise Event/Bank/playing ID，以及 Unity Clip/AudioSource 都不进入业务数据或业务句柄。适配器必须明确资源所有权，完成后归还，过期句柄不能停到复用后的实例。
- **待评审**：首版只播放预加载 2D Clip；传入 Emitter 会明确返回不支持，后续 3D 与跟随数据尚未确定。同步 Play 只表达适配器能立即启动或立即告知失败；等 Bank/Clip、撤销待播、自然完成是否通知业务，以及回调线程与上下文销毁策略，都要先确认。不要无依据地把排队当作已播放。

## 接入和验收

1. 首接 Unity 原生。Project3D 已核实为 Unity 2022.3.62f3c1（ProjectSettings/ProjectVersion.txt）。用同一业务键、同一调用入口；由装配调用方提供逻辑键到已加载 AudioClip 的映射，适配器只持有引用，不负责卸载 Clip。每次播放拥有独立 2D AudioSource，挂在装配指定的根节点下。验收出声链、单次停止、自然结束与声音节点回收；3D 和等待音频加载不在此轮。
2. Wwise 顺延：不安装、不接入。将来根据目标平台、授权和 Unity Integration 与 SDK 兼容矩阵，确认 Event、Init Bank 与业务 Bank 部署，再用同一个业务调用验证可替换性。
3. 隔离候选已用两个测试替身跑过 19 项 C# 契约断言（可停、只播），不是实际插件或有声验收，也不代表本方案已经定稿。

## Stars 仅作核实

固定提交 `766727b6a6fa3bf7d4b0fd86695895fe16dc7963`：`Assets/Wwise/Deployment/API/Handwritten/Common/WwiseTypes/AkWwiseEvent.cs:3–9` 和 `Assets/Scripts/StarGame/Service/SoundManager/SoundManager.cs:829–874` 确认 Wwise；`Assets/Resources/Properties/SoundbanksInfo.xml:24,39,66` 确认平台输出中的 Event 和 Bank 配置关联。旧工程 `SkillStageFrame.cs:210–218` 的 100ms 晚到规则与 `SoundManager.cs:743–757` 的事件名加对象停止方式不作为本模块设计依据。
