# 资源配置与应用生命周期接入

## 目标

- `Assets/Game/Runtime/Settings` 增加公开的全局品质接口和 Low、Medium、High 档位。默认 Medium，提供 `SetQualityLevel` / `GetQualityLevel`，拒绝无效枚举。AppMain 在启动时读取当前值，设置界面以后可以共用此接口。运行中修改全局值，已有 ResourceManager 当前使用启动档位。池动态迁移、设置界面和跨会话持久化留待后续。
- 将 ResourceManager 的所有 Inspector 默认值和逐地址池配置移出。使用可编辑 JSON 作策划源，Python 3 标准库工具生成 Game 层 `ResConfig.cs`，按档位返回资源和池参数。源数据包含全部三档全局预算、缓存时间、默认池容量/TTL，并支持逐地址默认配置及每档覆盖（容量、预热数量、TTL，TTL 支持继承）。三档初始值沿用当前行为（30、0、60 秒，64、8、16，未配置地址容量 16），实际池地址由策划提供，当前为空。工具要支持 `--help` 和 `--check`，可覆盖输入输出路径，校验三档和池配置，不依赖联网，先校验后写，保持稳定生成及参数说明。仓库来源 https://github.com/BoyLei/LGameFrameWork。文档说明用法、输入字段、影响和恢复，包含 Windows 与 macOS 用法。配置模型采用最小实际需要的具体类型，Game 引用框架，框架不引用 Game，也不复制游戏全局品质类型。
- `ResourceManager` 改为普通 C# 服务，由已有唯一 `AppMain` 持有并通过 `AppMain.Instance.Resources` 公开；不再有 MonoBehaviour、Inspector、独立自动更新或额外全局实例。UnityAppEntry 继续作为唯一 Unity 适配器，将持久化宿主 Transform 交给 AppMain，在 Update 驱动资源，在 LateUpdate 保持原共享回收工厂调度。ResourceManager 持有自己创建的池根和 staging，借出仍进入活动场景；关闭完成才销毁服务创建的子节点，宿主由 UnityAppEntry 所有。AppMain 通过明确的停止入口请求现有 Shutdown，并继续 Tick 直到 IsShutdownComplete 后撤下 AppMain.Instance。若 Unity 直接销毁入口、结束 Play 或进程退出，没有后续帧时，仅走安全的尽力收尾并如实记录，保留确认销毁之前不释放 Prefab 句柄的规则。无资源的关闭可即时完成。旧 IResourceService、样例及测试继续留在原处，AppMain 停止装配旧服务。项目没有引用 ResourceManager 脚本 GUID 的场景或 Prefab。

## 修改范围与契约

- 查看 AGENTS.md、Docs/Standards 三份规范、现有 ResourceManager、Operations、ObjectPoolManager、PoolQuality、AppMain、UnityAppEntry、LGame.Game.asmdef 和模块 DESIGN/HANDOFF。删除仅有旧 Inspector 用途的档位定义前确认引用。必要时更新静态契约检查、README 和上述文档的相关现行表述。保留用户已经修改的 HANDOFF.md 与 next-round.md 内容，允许在其基础上增量同步当前状态。所有新增 Unity 资产及目录补 .meta。
- 避免新增无调用的泛型配置层。保留 Spawn、Load、Recycle、手动预热、显式清池、请求取消及实例/借用版本/引用计数契约。允许变更 AppMain.Resources 类型、配置入口及驱动入口。启动失败不得留下已公开的 AppMain 或半初始化的根对象。若实现涉及开放式的关停时序变更，先报告主线程。
- 历史 Addressables 版本无需升级。实际编辑器 2022.3.62f3c1，Addressables 1.21.21。不要强行退出用户打开的 Unity 或安装新版编辑器/更换工程。

## 验收

1. 使用工具的 --check 检查提交产物和重跑一致性。用临时输入和输出验证三个不同档位可生成不同预算/池容量、池配置继承/覆盖，以及缺档或非法预热导致错误并保留原输出。
2. 先运行直接相关的定向 Unity EditMode 测试，覆盖档位查询、全局品质设置、启动配置与装配；若现有没有这些用例，添加最小定向用例。再用同一轮 PlayMode 进程验证启动入口唯一、每帧推进、显式关闭至少跨帧并保留业务实例销毁确认与仓库旧资源回归必要用例。测试类命名建议 QualityResourceConfigTests 和 ResourceBootstrapTests，实际命名写进报告。优先把验收放现有工程。如 Unity 项目正在被用户打开且无法进行定向运行，向主线程报告并记录替代检查、日志和未验收项。
3. 运行 python3 Tools/validate_framework.py、git diff --check 和相关文件的 UTF-8 无 BOM / LF / 末尾换行检查。不要将替身或静态检查写为 Unity 测试通过。

## 交接

主线程负责验收，worker 实现并写 RESULT.md，包含改动文件、实际命令和结果、未验证项及日志路径。两份报告为这次派工的交付记录。
