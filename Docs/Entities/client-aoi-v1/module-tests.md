# Verification
Eleven Unity NUnit tests authored; actual Unity run pending, no Mac or Unity touched. The cloud C# harness compiles the same candidate and test code against a deliberately minimal UnityEngine.Vector3 and NUnit compatibility layer; its run does not establish Unity integration or real loader/presentation behavior. Initial outside registration and no generated change are kernel evidence only, not a live view test.

## Cloud C# result
Final source manifest SHA-256 6c611ecd4551627cd3ffecacc14743e97c992fddc62a45d3833a9fc0a3001ba1; all four files verified. Official Linux .NET SDK 8.0.428 compiled Release and ran the exact kernel/test source with the listed minimal stand-ins: 11 passed, 0 failed (exit 0). This included provisional first-registration transitions in both full-scan and dirty paths, cross-manager rejection, old batches, and hysteresis. This does not exercise Unity engine, the real NUnit runtime, async activation, resource loading or any production entry point. Unity acceptance remains pending.

## Mac 原工程真实 Unity
2026-12-18（UTC+8）使用 Project3D（基线 HEAD 16a4246）及 Unity 2022.3.62f3c1，在原项目以 EditMode 运行 `LGame.Game.Tests.ClientAoiTests`。Unity NUnit XML：11/11，通过 11，失败 0，跳过 0。源和测试均与云端冻结输入逐字节一致。运行没有创建其他工程，也没有验证生产实体、FX、预取或主场景。
- 本机报告：`/Users/dl/Code/Project3D-AOI-Transfer.aTsP7W/Project3D-ClientAOI-EditMode.xml`，SHA-256 `b56cd9fec6e04c3f0f9773a0eb6ff932f2e6ab12f40bd5467b293faa62410221`。
- 本机日志：`/Users/dl/Code/Project3D-AOI-Transfer.aTsP7W/Project3D-ClientAOI-EditMode.log`，SHA-256 `b2259a853cd510f621bd5b92a21695c7224521617edf4a10ecb14558944d67c5`（生成回执时记录）。
- Unity 在写出完整 XML 后退出阶段滞留；按该批次日志文件确认进程身份后，仅结束该测试进程，原项目锁已经释放。不把该进程记作自然退出 0；XML 结果不变。
