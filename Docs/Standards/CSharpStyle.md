# C# 代码规范 v0.1

2026-11-29 起用于新代码和实质修改的代码。已有代码按任务逐步统一，不进行全仓格式化，也不为风格修改序列化字段或类型。

全局规范维护于 [BoyLei/agent-standards](https://github.com/BoyLei/agent-standards)，通用 C# 基线见其中的 `standards/CSharp.md`。本文保留本项目的具体约定；项目明确规范优先于全局默认。更新通用规则时，同步维护全局规范正文并重新运行其 `tools/install.py`，不要手改生成的全局 `AGENTS.md`。

本工程的日常同步入口为 `python3 Tools/sync_agent_standards.py`，用途、远程／本地仓库地址、安装目标与恢复方式见 [工具说明](../../Tools/AgentStandards.md)。编写可重复使用的工具时，同时遵循全局仓库的 `standards/ToolScripts.md`（工具脚本规范）。

## 来源与适配

以 [.NET runtime C# Coding Style](https://github.com/dotnet/runtime/blob/main/docs/coding-guidelines/coding-style.md) 的通用风格为基础，结合 [Unity 官方风格指南入口](https://activation.unity3d.com/resources/c-sharp-style-guide-unity-6) 的 Unity 场景，形成以下项目规则。本文是项目的实际依据，不将外部文档整份作为强制要求，也不声称逐条采用 Unity 6 指南。

主要差异：保留现有私有字段 `camelCase`，不采用 runtime 的 `_camelCase`、`s_` 字段前缀。语法和 API 以工程 Unity 2022.3 的实际支持范围为准；不直接照搬现代 .NET 或 Unity 6 示例。编译器能力参考 [Unity 2022.3 文档](https://docs.unity3d.com/2022.3/Documentation/Manual/CSharpCompiler.html)。

## 设计与抽象约束

- 从满足当前需求的最小实现开始。不为假设的未来需求预建扩展点、配置项、通用框架或抽象层。
- 默认使用具体类型。只有存在明确的替换、依赖隔离、外部契约或测试边界需求时才引入接口；不为每个类配套接口，也不因“以后可能替换”而增加接口。
- 参数只传入完成操作实际需要的数据或依赖。只需要一个值时，不传入整个配置、上下文或服务容器；也不把本来属于同一概念的对象机械拆成大量参数。
- 不为减少参数数量而创建只有一次用途、没有独立含义的参数对象。多个值具有共同业务含义、约束或生命周期时，再考虑封装。
- 分层、包装和方法提取应能说明当前收益，例如隔离外部依赖、集中业务规则、消除真实重复或降低理解成本。仅转发调用、改名或增加跳转且没有明确收益时，不增加这一层。
- 先确认重复代码是否表达同一规则，再决定是否复用。不要仅因代码形状相似，就将不同业务或生命周期的逻辑合并。
- 失败处理遵循实际契约。对外部输入和可能失效的 Unity 对象做必要检查；内部约定被破坏时，不用静默返回、默认值或空实现掩盖问题。

### 回收对象的所有权

- 模块通过回收工厂的 `Create` 取得对象的使用权，通过工厂的 `Release` 归还对象。归还前必须清除所持的长期引用，包括字段、集合、索引和待处理队列。仍可能访问该对象的回调或任务必须先结束，或先解除对对象的引用。
- 归还后，原调用方不得继续持有、访问或传递该对象，也不得再次归还。工厂调用对象的 `IRecycle.OnRecycle()` 完成清理后，该对象才可再次借出。

## 命名

| 对象 | 规则 | 示例 |
| --- | --- | --- |
| 类、结构体、枚举、方法、属性、事件 | PascalCase | ResourceScope、LoadAsync、IsReleased |
| 接口 | I + PascalCase | IResourceService |
| 私有字段（含静态字段）、参数、局部变量 | camelCase，无前缀 | resourceService、maxCount |
| 常量、枚举成员 | PascalCase | MaxCount、Loading |
| 泛型参数 | T 或 T + 含义 | T、TAsset |
| 异步方法 | Async 后缀 | InitializeAsync |

- 布尔名称表达判断，如 `isReady`、`HasTarget`；避免含义不清的缩写。
- 文件名与主要类型名一致。通常一个文件一个主要类型，紧密关联的私有嵌套类型可放在同一文件。
- 重命名脚本、类型或职责时，同步检查相关字段、参数和局部变量，包括机械替换涉及的引用。更新仍沿用旧类型或旧职责的名称；集合名称应体现元素或索引用途，例如按实体 ID 索引的 `EntityView` 字典用 `entityViewsById`。变量名称已准确表达用途时可以保留。
- 命名空间使用点分层、块级声明。框架沿用 `LGameFramework.<模块>`；新游戏代码使用 `LGame.Game.<功能>`。现有 AppMain 命名空间和 asmdef 的 rootNamespace 暂不迁移。

## 格式与语言

- UTF-8、LF、四空格缩进、末尾换行；花括号另起行。
- if、循环等控制语句始终使用花括号，包括单行逻辑。
- using 位于命名空间之外，System 在前；移除未使用引用。
- 类型明显时可使用 var，例如 `var scope = new ResourceScope()`；类型不明显时显式声明。
- 使用 `int`、`string` 等语言关键字；显式写访问级别，修饰符如 `private readonly`。
- 简短只读属性可以用表达式体；含多个步骤的方法使用普通方法体。
- 字段优先 private，引用不再赋值时使用 readonly；避免为了方便而暴露可变状态。
- 不用固定行数或字符数机械拆分代码；保持单一职责和易读的控制流。

```csharp
using UnityEngine;

namespace LGame.Game.Battle
{
    /// <summary>
    /// 控制生命条对象的显示状态。
    /// </summary>
    public sealed class HealthView : MonoBehaviour
    {
        [SerializeField] private Transform healthBar;

        private bool isVisible;

        public bool IsVisible => isVisible;

        public void SetVisible(bool visible)
        {
            if (healthBar == null)
            {
                return;
            }

            isVisible = visible;
            healthBar.gameObject.SetActive(visible);
        }
    }
}
```

## Unity 补充规则

- Inspector 字段默认 `[SerializeField] private`，仅在确有外部写入契约时使用 public 字段；配置数据类型按实际序列化需求设计。
- Unity 消息保留准确签名；初始化放在适合的 Awake / OnEnable 等阶段，不在 MonoBehaviour 构造器操作 Unity 对象。
- 成对管理订阅与退订、注册与注销，生命周期选择需一致；不要依赖对象销毁来自动移除外部事件订阅。
- UnityEngine.Object 的有效性检查使用 Unity 支持的 `== null` 等方式；不要用 `?.`、`??` 替代已销毁对象检查。
- Runtime 不引用 UnityEditor；编辑器功能放入对应 Editor 边界。
- 重命名序列化字段前评估 `FormerlySerializedAs`；类型或命名空间迁移单独检查引用，不能只改文本。
- 性能敏感循环避免重复查找组件、无必要分配与逐帧日志；具体性能规则后续按模块补齐。

## 异步、异常和注释

- 一般异步 API 返回 Task / Task<T>。Unity 消息等必须返回 void 的异步入口需内部处理异常。
- 不使用 Wait / Result 阻塞主线程；Unity 对象操作和现有资源服务调用在主线程执行。
- 等待期间对象可能退出，完成后检查生命周期，必要时回收结果。取消与所有权依各模块实际契约处理，不假设 API 已支持取消。
- 区分离约失败与可预期失败：调用方违反前置条件（如操作已关闭的对象、非法参数、重复注册）属于代码错误，抛出异常让问题尽早暴露；运行时正常可能发生的失败（如对象已失效、查询不到、加载失败）用返回值或 Try 方法表达，由调用方显式处理。
- 同一模块内同类失败使用同一种表达方式，不混用异常、静默返回默认值和仅记录日志。
- 不静默吞掉异常，不在多层重复记录同一个异常；在能处理的边界恢复或记录并反馈。
- 类声明前必须写明该类的功能与职责，使用中文 XML 文档注释（`/// <summary>`），不要仅重复类名。
- 重要方法声明前应说明方法用途，以及必要的参数约束、线程、所有权、失败语义或副作用；公共 API 需要说明这些契约时使用 XML 文档注释。名称与实现足以直观表达含义、且没有额外契约的方法可以省略注释。
- 修改类或方法后，必须检查并同步更新受影响的注释，使其与当前功能、行为和契约一致；不保留过期说明。普通注释说明原因，默认中文。

## 自动化与执行边界

根目录 [.editorconfig](../../.editorconfig) 配置自有 C# 源码的基础格式及部分命名建议；第三方和 Unity 模板代码不纳入这些新增规则。Rider、Visual Studio 等对规则的支持程度不同，命名提示也不等于编译错误。

生命周期、序列化、性能及完整命名规则仍需开发者和 AI 审阅。当前不安装分析器、不增加 CI 门禁、不执行自动修复；后续如需强制检查，另行配置并验证。
