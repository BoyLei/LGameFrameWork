# 资源目录与分包规范 v0.1

状态：2026-11-29 确认第一版组织方向，适用于新增资源。本文规定归属目录与 Addressables 分包原则，资源根目录已落地；具体模块/地图、Group 和场景加载功能尚未创建。

## 范围

- 使用 Addressables 管理动态资源，按模块/功能划分资源归属，按共同使用的生命周期划分 Bundle。
- 主场景常驻，业务/战斗场景采用 Additive 加载方向；为未来大地图区块场景预留目录。
- 场景内部的特效、动画、Prefab、模型、贴图、烘焙数据等具体组织和制作规范留待后续讨论，本版不规定其子目录。
- HybridCLR 代码分包、远端更新、CDN、具体 Group/Label 配置及自动分组工具均为 TODO。

## 一、目录归属

下面是目标结构。只在有实际资产时创建目录；示例模块和地图不要求提前建立。

```text
Assets/
  Game/
    Runtime/
      Bootstrap/                    启动与服务装配
      Features/
        Shop/                       商店 C# 代码
        Auction/                    拍卖行 C# 代码
        Tutorial/                   新手引导 C# 代码
    Editor/                         游戏编辑器代码
    Content/
      Common/                       多模块共用的资源
        UI/
        Fonts/
        VFX/
      Modules/
        Shop/
          Prefabs/
          Textures/
          Animations/
          Materials/
          VFX/
          Audio/
          Configs/
        Auction/                    按实际资源类型增加子目录
        Tutorial/                   按实际资源类型增加子目录
      Worlds/
        World001/
          Shared/                   同一地图内多个场景/区块的共享资源
          Chunks/
            Chunk_00_00/            区块资源归属根，内部细则 TODO
            Chunk_00_01/
  Scenes/
    Bootstrap/                      轻量入口/常驻主场景
    Battle/                         独立战斗场景文件
    Worlds/
      World001/
        World001_Global.unity       可选地图级场景
        Chunks/
          World001_Chunk_00_00.unity
          World001_Chunk_00_01.unity
  Settings/                         工程与 URP 配置
```

- `Assets/Scenes` 统一存放 `.unity` 场景文件；`Content/Worlds` 存放地图内容资产。场景名与对应地图/区块目录保持可辨识的对应关系。
- 目录名使用英文 PascalCase，已有 Unity 特殊目录名保留；区块采用 `Chunk_XX_YY` 的示例形式。坐标范围、负坐标、地图编号的正式编码规则留待地图设计确定。
- 模块目录内部按类型分类；例如商店专用 UI Prefab 放在 `Modules/Shop/Prefabs`，专用贴图放在 `Modules/Shop/Textures`。
- 其他资源类型有实际内容再增加清晰的类型目录，不要求每个模块创建全部子目录。
- 代码放 `Runtime/Features/<Module>`，资源放 `Content/Modules/<Module>`，两边使用一致的模块名称。Editor 代码不放进 Content。
- Common 只接收确有跨模块使用需求的资源，不作为暂未分类资产的存放处；地图局部共享资源优先归到该地图 Shared。
- Shared 是资源归属概念，不要求整个目录打成一个包；同理 Common 不等于常驻内存。
- 可复用战斗资源等其他领域归属，在相应模块出现时补齐，不强行放入全局 Common。

## 二、目录、Group 与 Bundle

目录负责维护，Group 负责配置构建方式，Bundle 是构建产物。禁止将“一个目录”“一个 Group”“一个 Bundle”视为必然等价。

| 资源集合 | 第一版分包方向 |
| --- | --- |
| 商店、拍卖行、新手引导等模块专属资源 | 每模块从独立 Group、Pack Together 起步 |
| 同一模块的 Prefab、贴图、动画、特效等 | 默认允许同包，不仅按资产类型拆包 |
| 全局 Common | 按实际共享范围和生命周期拆分，避免一个无限增长的公共包 |
| 地图 Shared | 按地图共享范围组织，按实际使用再决定包粒度 |
| 场景文件 | 场景专用 Group，Pack Separately，使各显式场景条目独立打包 |

- 模块内部出现独立加载/释放需求或大型内容时，才细分 Group/Bundle；不预先创建大量小包。
- Group 名称可以使用 `Module-Shop`、`Common-UI`、`World-World001-Scenes` 等表达归属。它们是示例，完整命名和工具规则尚未确定。
- 场景与非场景资源即使在同一 Group，也会分开打包。因此“一场景一包”指场景分包粒度，不承诺一个场景运行所需数据都只存在于该文件中。
- 只供单场景使用的依赖可以随场景打包；跨场景/区块的共享依赖显式划归共享 Group，避免无意重复。场景内部资产的具体清单、布局和拆分细则为 TODO。
- Group 配置、依赖和实际包数量最终通过真实内容构建及 Build Layout Report 验证，不能仅凭文件夹判断。发现隐式依赖重复时，根据复用价值决定提取或保留，不机械地全部提升到 Common。

## 三、多场景边界

- 入口/常驻主场景保持轻量，放服务与全局对象；独立战斗或地图场景 Additive 加载、退出时卸载。
- 未来地图可以使用地图级 Global 场景与多个区块场景组合；Global 是否需要以及所含内容另行设计。
- 常驻场景不等于 Active Scene；Active Scene、相机、环境和动态对象归属的规则随场景模块补齐。
- 动态加载资源的所有权单独管理，不能将场景卸载视为所有资源句柄已释放。现有 IResourceService 尚未提供场景 API。
- 当前只确定场景组织方向，不实现地图流式调度，也不规定场景内特效、动画、Prefab 的细节。

## 四、现有工程衔接

- 原 Content 根级类型目录仅含说明文件，已保留 .meta/GUID 调整为 Common、Modules、Worlds 三个入口及框架 Samples/ResourceDemo/Prefabs；说明文件已更新用途。
- 后续迁移先盘点归属和引用，再保留 `.meta`/GUID 移动；同时核对 Addressables 地址，不因物理路径变化自动改变已有地址。
- 现有 `SampleScene`、框架 Samples、URP Settings 保持原位；框架示例不混入游戏模块目录。
- 已调整实际资源根目录及示例生成路径；不创建示例模块/地图或占位资产、不修改 Group、不更改资源加载 API。

## 五、后续补齐

场景内部资产结构；资源文件名/前缀；Addressables 地址与 Label 命名；图集、材质与 Shader 共享；烘焙数据；资源导入与预算；构建分析工具；HybridCLR DLL 分包与加载顺序。

HybridCLR 未来可以将编译后的 DLL 字节作为资源分发，但代码程序集与资源 Bundle 不要求同粒度；不得将释放 Bundle 等同于卸载程序集。本版不拆模块程序集、不实现热更新。

## 参考

- [Addressables 1.21 分包策略](https://docs.unity.cn/Packages/com.unity.addressables%401.21/manual/PackingGroupsAsBundles.html)
- [Addressables 1.21 场景与依赖](https://docs.unity.cn/Packages/com.unity.addressables%401.21/manual/LoadingScenes.html)
- [Build Layout Report](https://docs.unity.cn/Packages/com.unity.addressables%401.21/manual/BuildLayoutReport.html)
- [HybridCLR 对资产组件的支持](https://www.hybridclr.cn/en/docs/basic/monobehaviour)
