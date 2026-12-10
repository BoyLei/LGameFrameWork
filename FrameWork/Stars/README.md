# Stars

本图册基于 [BoyLei/Stars · 766727b](https://github.com/BoyLei/Stars/tree/766727b6a6fa3bf7d4b0fd86695895fe16dc7963) 静态分析 Unity 客户端及 xLua 业务源码，不包含可直接运行的完整工程。

[图册入口](index.html) · [源码覆盖清单](Coverage.html) · [设计分析](Design-Analysis.html) · [三轮独立复核](Independent-Review.html)

## 模块导览

- [Stars · 全项目架构与跨模块主链](Overview/Overview.html)：项目分层：实线是源码连线，虚线是资产或迁移边界、一次世界逻辑帧如何穿过不同层、一条开背包路径，跨语言不止一次。
- [01 · 启动、热更新与应用组合根](01-Boot/01-Boot.html)：启动关键类与实际入口、首屏准备和加载门槛、AppMain 中可直接读取的安装顺序。
- [02 · Module 内核与消息分派](02-ModuleKernel/02-ModuleKernel.html)：模块基类与管理器、先订阅或先发消息，再创建模块、实例与释放。
- [03 · 在用网络：字节流、线程与游戏分派](03-Network/03-Network.html)：主路径接口：谁持有 Socket、谁订阅包、传输、解码、订阅与业务所有权、普通包与立即处理包的区别。
- [04 · 网络 V2：独立运行核与迁移适配](04-NetworkV2/04-NetworkV2.html)：从兼容 API 到传输、generation 保护接收和事件泵入口、接口与连接生命周期。
- [05 · xLua：脚本解析、消息回调与两端边界](05-XLua/05-XLua.html)：两种 Lua 表：环境、返回对象与 C# 委托、非 SLUA 分支：LuaEnv、资源装载与回调、BagModule 中跨语言和纯 Lua 两条路。
- [06 · UI 框架：C# 宿主、Lua 窗口与背包闭环](06-UI/06-UI.html)：UI 类族与 Lua 回调表、背包：Lua 调 C# open，C# 再进入 Lua、关闭窗口不是必然销毁。
- [07 · 现行战斗与实体技能时间线](07-Battle/07-Battle.html)：运行实例、阶段与表现出口、一次技能帧：先处理待删实例，再推进阶段、主调用链。
- [08 · 战斗重构：阶段调度器与执行器两条线](08-BattleRefactor/08-BattleRefactor.html)：接口、实现与可替换依赖、调度、双轨事件与分支、调度与有限容量。
- [09 · 实体工厂、控制器与异步表现](09-Entity/09-Entity.html)：C# 继承树和两类池、英雄模型异步返回与两阶段回收、实体、表现与数据的边界。
- [10 · Addressables 资源、预载、配置与回收](10-ResourceData/10-ResourceData.html)：资源、请求与配置所有权、普通资源与文本预载是两种通道、普通资源请求。
- [11 · 地图逻辑、场景切换、增量场景与寻路](11-World/11-World.html)：地图、场景与导航的职责、普通切图、预载复用与回到地图逻辑、地图层。
- [12 · 业务模块：登录、任务、背包与共享数据](12-Business/12-Business.html)：从业务入口到持久数据的边界、任务消息链：订阅者在 Lua，分发器在 C#、C# 业务与 Lua 业务。
- [13 · 表现与外围服务：Timeline、Wwise、特效、渲染和平台](13-Presentation/13-Presentation.html)：表现服务与接口边界、一条剧情声音的下钻路径、触发与输出。
- [14 · 工具链、生成内容、第三方与包边界](14-ToolsPackages/14-ToolsPackages.html)：编辑器入口、工程包声明与输出、工具的对象与方法、工具为何在项目里。
