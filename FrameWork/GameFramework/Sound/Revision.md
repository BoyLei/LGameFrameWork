# 声音：设置失败后的资源归属

- 分开画无候选和 Helper 拒绝两条路径。无候选时未交给代理；Helper 返回 false 时，代理已经保存了该资产，管理器仍会立即调用 ReleaseSoundAsset。以后若该代理 Reset 且字段仍持有此资产，还可能再次调用 ReleaseSoundAsset；具体释放效果由注入实现决定。
- 生命周期图把有／无资产两支汇合到恢复默认值和 ISoundAgentHelper.Reset。StopSound 对加载中的请求是逻辑取消，和按序号查已装载代理的路径分开。

## 对照源码

- [SoundManager：加载中停止](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.cs#L509-L528)
- [SoundGroup：候选选择和拒绝](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.SoundGroup.cs#L152-L203)
- [SoundAgent：保留字段、重置与释放](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.SoundAgent.cs#L372-L417)
- [SoundManager：失败后立即释放](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.cs#L635-L664)
