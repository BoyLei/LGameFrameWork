# 音频验证

- C# 契约：`dotnet run --project Docs/Audio/Verification/ContractTests`，使用两个测试替身。
- 真 Unity 隔离 PlayMode：使用 Unity 2022.3.62f3c1 建立独立空项目。复制音频三份生产 C# 到隔离项目 Assets/Audio、AudioProbeEntry.cs 到 Assets/Editor、AudioProbe.cs 到 Assets/Probe；启用内置 Audio 模块。以正常用户会话运行 `Unity -batchmode -projectPath <隔离项目> -executeMethod AudioProbeEntry.Run -logFile <日志>`，不加 -quit。日志必须出现 11 条 AUDIO_PROBE PASS 和 AUDIO_PROBE COMPLETE，进程应退出 0。不要把探针复制到主工程 Assets。
- 本次 11 项引擎状态通过：实际 AudioSource 同键双播、独立停止、自然完成和销毁均已观察到。未做人耳试听。没有把 AudioPlayer 接入主工程共享装配。
