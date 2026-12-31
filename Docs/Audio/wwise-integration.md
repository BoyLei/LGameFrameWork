# Wwise 第二后端：隔离候选，未接入主工程

Unity 原生仍是已通过 PlayMode 的后端，AudioPlayer、业务 API 和默认选择不改。已编写 Wwise 适配器候选：逻辑键由宿主映射为 Wwise Event 名，发声物体、SoundBank 与原生 PlayingID 都留在集成边界。每次播放用独立 PlayingID；结束回调失效句柄；按实例停止时只调用 StopPlayingID；无效 ID 和主动停止用各自 cookie 撤销回调，不按事件或发声物体批量停止。暂与 Unity 后端保持同样的 2D 范围，不支持位置/跟随；实际 2D 由 Wwise Event 播放内容配置决定。

## 已核对与缺口

- 本机应用目录、用户应用目录和 Project3D 未找到可用的 Audiokinetic Launcher、Unity 集成或 SoundBank，尚无本项目合法的测试 Event/Bank。未下载、安装、拷贝或修改第三方包。
- Stars 固定提交 766727b6a6fa3bf7d4b0fd86695895fe16dc7963 的 `Assets/Wwise/Version.txt` 是 SDK 2019.2.15（Unity Integration 2019.2.15.2215），仅用于核实类型签名，不沿用版本、代码、配置或资产。该版本 Mac wrapper `Assets/Wwise/Deployment/API/Generated/Mac/AkSoundEngine_Mac.cs:239,460,496` 分别显示带回调的 PostEvent、取消专属 cookie 和 StopPlayingID；`Assets/Wwise/Deployment/API/Handwritten/Common/AkCallbackManager.cs:143–158` 可看到按 cookie 清理。真实目标版本安装后须重新用其生成 API 编译，不把旧签名当兼容保证。
- 14 项 C# 测试使用自写 SDK 替身，覆盖同事件并播、独立 Stop/跨播放器保护、自然结束、极短同步完成、无效 Event 和回调释放、引擎未初始化。未知逻辑键与已映射但原生事件拒绝分开报告。未编译真实 SDK，也未跑 Wwise PlayMode。原生返回非零 ID 仅代表 post 被接收，不能等同听到声音；缺失媒体/Bank 等行为必须使用真实版本验证。

## 解除阻塞与定向验收

1. 用 [Audiokinetic Launcher](https://info.audiokinetic.com/wwise-product-launcher-introduction) 登录项目授权账号；核对支持 Project3D Unity 2022.3.62f3c1、macOS arm64 和目标平台的 Wwise Integration/Authoring 匹配版本。在独立 Unity 工程集成，不先改主工程 Packages、ProjectSettings 或共享装配。官方的 [Wwise Gyms](https://github.com/audiokinetic/Gyms) 可作为许可明确的验证参考，但它不自带引擎集成。
2. 生成一条自制短音，不用 Stars 资产；在 Wwise 建 2D 播放 Event，生成同版本、macOS 对应的 Init Bank 与测试 Bank/媒体。隔离场景装配 Wwise 初始化、已注册 GameObject 和监听者；运行前加载银行并保证直到测试完成。
3. 编译和执行真实测试：正常 Post；同一 Event 两次独立非零 PlayingID；停止 A 不影响 B；B 的 EndOfEvent 后 Stop 返回 false；测试未映射键、映射到不存在或未加载 Event、Bank/媒体缺失，确认状态、回调清理和诊断。调用 Play/Stop、映射与 Bank 生命周期在游戏线程。先主动 Stop 所有仍持有的句柄，再卸载 Bank、销毁专用 emitter 或关闭引擎；本候选没有全局扫表或批量生命周期接口。全程不需要改业务 API。
