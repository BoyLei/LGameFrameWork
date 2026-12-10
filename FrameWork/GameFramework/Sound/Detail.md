# Sound｜模块源码导读

一次 PlaySound 是一个独立序号；资源加载成功不等于播放成功。实际播放前，目标 SoundGroup 还须选中可用的 SoundAgent。

## 架构图：一次操作如何完成

![运行时路径](architecture.svg)

[可编辑 DOT](architecture.dot)。箭头表示调用或回调，不代表线程切换。

## 类图：谁保存谁、谁调用谁

![类型关系](classes.svg)

[可编辑 DOT](classes.dot)。空心三角为继承／实现；实心菱形所在的一端维护容器或字段，不表示对底层资产独占。节点中的类型名省略命名空间；私有嵌套类型按下方文件辨认。

## 源码里容易读错的边界

1. 传给 Resource.LoadAsset 的 priority 是加载优先级；PlaySoundParams.Priority 才决定能否抢占代理。遍历时遇空闲即选；低于新声音优先级的代理按较低优先级比较；允许同级替换时，同级分支按 SetSoundAssetTime 与当前候选比较。不是全组统一按时间排序。
2. StopSound 在加载中仅记序号；已播放则由组查代理停止。SoundAgent.SetSoundAsset 会先 Reset 释放旧资源；随后记录新资源并交给 ISoundAgentHelper。Mute 和 Volume 由组与代理本地值共同决定。
3. 失败区分 SoundGroupNotExist、SoundGroupHasNoAgent、LoadAssetFailure、IgnoredDueToLowPriority、SetSoundAssetFailure。组选择或设置失败后管理器释放已加载的 soundAsset；SetSoundAsset 在 helper 返回前已保存字段，因此不要从图推断本版本所有失败路径都保证恰好释放一次。
4. Referenced 为真的 PlaySoundParams 才走相应的 ReferencePool.Release；不要在事件外长期持有临时参数。LoadAssetFailureCallback 中未显式归还 PlaySoundInfo。此模块不实现 Unity AudioSource 或音频解码。

## 关键实现入口

- [SoundManager.cs · L437–491](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.cs#L437-L491)
- [SoundManager.cs · L509–531](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.cs#L509-L531)
- [SoundManager.cs · L614–721](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.cs#L614-L721)
- [SoundManager.SoundGroup.cs · L1–303](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.SoundGroup.cs#L1-L303)
- [SoundManager.SoundAgent.cs · L375–419](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.SoundAgent.cs#L375-L419)

## 源文件与类型清单

**管理器、契约、嵌套实现与参数**

- [Constant.cs · L13–28](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/Constant.cs#L13-L28)：声音相关常量。
- [ISoundAgent.cs · L13–210](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/ISoundAgent.cs#L13-L210)：声音代理接口。
- [ISoundAgentHelper.cs · L15–164](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/ISoundAgentHelper.cs#L15-L164)：声音代理辅助器接口。
- [ISoundGroup.cs · L13–77](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/ISoundGroup.cs#L13-L77)：声音组接口。
- [ISoundGroupHelper.cs · L13–16](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/ISoundGroupHelper.cs#L13-L16)：声音组辅助器接口。
- [ISoundHelper.cs · L13–21](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/ISoundHelper.cs#L13-L21)：声音辅助器接口。
- [ISoundManager.cs · L17–263](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/ISoundManager.cs#L17-L263)：声音管理器接口。
- [PlaySoundErrorCode.cs · L13–45](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/PlaySoundErrorCode.cs#L13-L45)：播放声音错误码。
- [PlaySoundParams.cs · L13–249](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/PlaySoundParams.cs#L13-L249)：播放声音参数。
- [SoundManager.PlaySoundInfo.cs · L12–78](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.PlaySoundInfo.cs#L12-L78)：
- [SoundManager.SoundAgent.cs · L17–421](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.SoundAgent.cs#L17-L421)：声音代理。
- [SoundManager.SoundGroup.cs · L17–303](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.SoundGroup.cs#L17-L303)：声音组。
- [SoundManager.cs · L17–754](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.cs#L17-L754)：声音管理器。

**事件参数**（图中按通知族归组；不是独立服务）

- [PlaySoundDependencyAssetEventArgs.cs · L13–143](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/PlaySoundDependencyAssetEventArgs.cs#L13-L143)：播放声音时加载依赖资源事件。
- [PlaySoundFailureEventArgs.cs · L13–130](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/PlaySoundFailureEventArgs.cs#L13-L130)：播放声音失败事件。
- [PlaySoundSuccessEventArgs.cs · L13–104](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/PlaySoundSuccessEventArgs.cs#L13-L104)：播放声音成功事件。
- [PlaySoundUpdateEventArgs.cs · L13–117](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/PlaySoundUpdateEventArgs.cs#L13-L117)：播放声音更新事件。
- [ResetSoundAgentEventArgs.cs · L13–39](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/ResetSoundAgentEventArgs.cs#L13-L39)：重置声音代理事件。

## 相邻模块

[基础设施](../overview/Infrastructure.md) · [Resource](../Resource/Resource.html)

分析对象仅为上述固定提交的 GameFramework C# 核心；不包含 UnityGameFramework 适配实现。
