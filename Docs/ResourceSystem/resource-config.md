# 全局品质与资源配置

策划 JSON 统一放在 `Assets/Game/Config`。技能等业务配置可以按功能建子目录，配套的 C# 类型描述各自的数据结构。

资源品质是启动配置。策划编辑 [ResourceQuality.json](../../Assets/Game/Config/ResourceQuality.json)，已有工具 [generate_resource_config.py](../../Tools/generate_resource_config.py) 根据这份 JSON 生成 Game 层的 `ResConfig.cs`。每档只创建一份只读配置，`AppMain` 启动时直接按档位取得。源 JSON 和生成文件都随源码提交。仓库来源为 [BoyLei/LGameFrameWork](https://github.com/BoyLei/LGameFrameWork)。

## 从仓库根目录生成

工具使用 Python 3.8+ 标准库。macOS 可以运行以下命令。

```bash
python3 Tools/generate_resource_config.py
python3 Tools/generate_resource_config.py --check
```

Windows 可使用 Python Launcher。

```powershell
py -3 Tools/generate_resource_config.py
py -3 Tools/generate_resource_config.py --check
```

默认输入、输出都相对于脚本所在仓库定位，与工作目录无关。`--input PATH --output PATH` 可指定测试文件或其他输出，输出的父目录需预先存在。`--help` 列出参数。工具打印实际读写路径，只有生成文件发生变化时才写入，且先验证全部输入，再原子替换输出。`--check` 只读，提交产物缺失、与源不一致或配置非法时退出码为 1。工具不联网，无需安装 Python 第三方包或认证，不改 Addressables、Unity 或用户设置。

遇到报错时，按字段提示修改 JSON 后重新生成。需要撤销一次配置修改时，可以恢复到修改前保存或提交的 JSON 版本，再生成并执行 `--check`。手工编辑生成文件会被下一次生成覆盖。修改配置字段时一并维护 JSON、生成工具和本文。

## Profiles

`profiles` 必须包含 Low、Medium、High，每一档填写以下所有字段。

| 字段 | 含义 | 约束 |
| --- | --- | --- |
| `prefabIdleSeconds` | Prefab 实例数归零后的缓存秒数 | 非负 |
| `assetIdleSeconds` | 普通资源引用数归零后的缓存秒数 | 非负 |
| `defaultPoolInstanceIdleSeconds` | 未设置单池 TTL 时使用的空闲秒数 | 非负 |
| `defaultPoolCapacity` | 没有逐地址配置的池容量 | 非负整数 |
| `scanBudget` | 每帧扫描实际销毁状态的实例数 | 正整数 |
| `destroyBudget` | 每帧处理已摘除实例与池清理的预算 | 正整数 |
| `entryBudget` | 每帧检查的缓存条目数 | 正整数 |

秒数须为有限数。容量为 0 时，借出的实例在归还时提交销毁。空闲实例达到 TTL 后，在下一次轮到该池时成为清理候选。资源 Tick 每帧自动按预算推进，手动 ReleaseExpiredPools 与 Tick 共用同一帧的预算。当前三档使用同一组初始值。

## 逐地址池

`pools` 是一个以 Prefab Addressables 地址作键的对象，允许为空。每个地址的 `default` 必须填写 `capacity`、`prewarmCount`、`idleSeconds`，可以用 `overrides` 按档位覆盖其中任意字段。合并后的预热数必须在 0 与容量之间，`idleSeconds: null` 表示继承所选档位的全局数值。示例地址仅用于演示结构。

```json
{
  "characters/hero": {
    "default": { "capacity": 8, "prewarmCount": 1, "idleSeconds": null },
    "overrides": {
      "Low": { "capacity": 4 },
      "High": { "capacity": 16, "prewarmCount": 3, "idleSeconds": 90 }
    }
  }
}
```

已配置的预热在首次资源 Tick 提交，实际实例按帧创建。填写需要预热的地址前，在当前工程的 Addressables 配置中确认该地址可加载。当前仓库的池表为空。

## 运行时入口

`GameQualitySettings.GetQualityLevel()` 读取当前全局品质，初始值为 `GameQualityLevel.Medium`。`SetQualityLevel` 接受三个已定义的档位。品质值存放在静态字段中。退出应用进程后恢复默认档；Unity Editor 禁用 Domain Reload 时，该值可能跨两次进入 Play Mode 保留。运行中切换品质会更新设置值，下次启动应用时按新档位装配资源服务。已启动的资源服务继续使用当次启动配置。
