# Network｜具名 TCP 频道、收发与包分派

[返回总览](../README.md) · [Network](../Network/Network.html) · [Download](../Download/Download.html) · [WebRequest](../WebRequest/WebRequest.html)

## 架构：谁发起、谁执行、何时回调

![Network 运行时架构](architecture.svg)

**入口与职责。** INetworkManager 以名字查找、创建、销毁频道；创建按 ServiceType 选择两个 TCP 实现之一，绑定五类频道通知。每个频道有自己的 Socket、发送 FIFO、接收 EventPool 和心跳状态。外部实现 INetworkChannelHelper 决定包头长度、包体编解码、连接准备及如何发心跳；业务包继承 Packet，按 Id 注册 IPacketHandler。不是一个全局收包队列，也不提供 HTTP。

**发送路径。** Send 入队，不等于网络已送达。每次频道 Update 尝试 ProcessSend；上次缓冲未清空则不能复写。基类把排队包依次经 Helper.Serialize 写入同一 MemoryStream；具体 TCP 类 BeginSend，EndSend 后推进 Position，若未发完继续发送，发完再 Reset。这里没有应用层 ACK、重传或自动重连策略。

**接收状态机。** ReceiveState 先准备固定长度包头缓冲，读不满继续积累；满后 Helper.DeserializePacketHeader 决定 PacketLength，再准备包体。长度为零才立即进包处理；负长度在准备包体缓冲时就抛异常，走包头错误分支，不调用包体解码。包体满后 DeserializePacket；非空 Packet 经 EventPool.Fire 入队，再为下一包头重置。两种频道共享这段状态机，区别在调用它的线程：Tcp 由 BeginReceive / EndReceive 回调推进；TcpWithSyncReceive 在频道 Update 内检查 Socket.Available 并循环同步 Receive。两者的连接、发送均是异步的。同步收包版的反序列化也占用更新线程时间。

**业务处理与线程边界。** 两种模式都在频道 Update 中派发队列：有注册的包 ID 走该处理器；未匹配时走已设置的默认处理器，否则在 EventPool 的派发栈抛异常，不转成 NetworkError。连接成功、断开、错误、自定义错误则经管理器直接转发，并不经过收包池，不能据此假设所有通知均在主线程。异步模式下连 Helper 的反序列化也可能处于 Socket 回调中。

**心跳、错误和释放。** Update 按真实时间累计心跳间隔，调用 Helper.SendHeartBeat，满足未收到包等条件时报告漏心跳次数；解析包时重置漏计数，可配置是否同时重置已走时间。报告漏心跳不等于自动断线。Socket/编解码失败可进入 NetworkError，协议解析还可独立给出 customErrorData；字节数为零的接收路径 Close。Close 清理 Socket、队列、计数与心跳；DestroyNetworkChannel 先解绑五个转发，再 Shutdown 并从字典移除；不调用频道的 IDisposable.Dispose。后者是单独处置收发缓冲对象的契约。五种外部通知分别为 NetworkConnected、NetworkClosed、NetworkMissHeartBeat、NetworkError、NetworkCustomError（参数完整类名见索引）。

## 类图与源码入口

![核心类型与关系](classes.svg)

关系按边标注：空三角指向基类或接口，实心菱形位于持有方；组合框列出同职责的多个类型，不表示它们互相继承。图的可编辑源：[架构](architecture.mmd) / [类图](classes.mmd)。

- 工厂与销毁：[Network/NetworkManager.cs:225–286](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.cs#L225-L286)
- 频道轮询及心跳：[Network/NetworkManager.NetworkChannelBase.cs:236–291](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.NetworkChannelBase.cs#L236-L291)
- 关闭与发送入队：[Network/NetworkManager.NetworkChannelBase.cs:368–462](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.NetworkChannelBase.cs#L368-L462)
- 发送缓冲、包头包体状态推进：[Network/NetworkManager.NetworkChannelBase.cs:493–635](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.NetworkChannelBase.cs#L493-L635)
- 异步接收：[Network/NetworkManager.TcpNetworkChannel.cs:210–284](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.TcpNetworkChannel.cs#L210-L284)
- 同步模式入口：[Network/NetworkManager.TcpWithSyncReceiveNetworkChannel.cs:84–94](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.TcpWithSyncReceiveNetworkChannel.cs#L84-L94)
- 同步读与解包：[Network/NetworkManager.TcpWithSyncReceiveNetworkChannel.cs:219–266](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.TcpWithSyncReceiveNetworkChannel.cs#L219-L266)

### 本模块源文件索引

每行定位类型定义；Manager 的多个 partial 文件共同构成一个管理器，不是彼此调用的多个管理器。

- [Network/AddressFamily.cs:13–30](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/AddressFamily.cs#L13-L30)
- [Network/INetworkChannel.cs:17–164](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/INetworkChannel.cs#L17-L164)
- [Network/INetworkChannelHelper.cs:15–73](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/INetworkChannelHelper.cs#L15-L73)
- [Network/INetworkManager.cs:16–93](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/INetworkManager.cs#L16-L93)
- [Network/IPacketHandler.cs:13–30](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/IPacketHandler.cs#L13-L30)
- [Network/IPacketHeader.cs:13–23](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/IPacketHeader.cs#L13-L23)
- [Network/NetworkClosedEventArgs.cs:13–52](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkClosedEventArgs.cs#L13-L52)
- [Network/NetworkConnectedEventArgs.cs:13–65](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkConnectedEventArgs.cs#L13-L65)
- [Network/NetworkCustomErrorEventArgs.cs:13–65](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkCustomErrorEventArgs.cs#L13-L65)
- [Network/NetworkErrorCode.cs:13–60](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkErrorCode.cs#L13-L60)
- [Network/NetworkErrorEventArgs.cs:15–93](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkErrorEventArgs.cs#L15-L93)
- [Network/NetworkManager.ConnectState.cs:14–42](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.ConnectState.cs#L14-L42)
- [Network/NetworkManager.HeartBeatState.cs:12–58](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.HeartBeatState.cs#L12-L58)
- [Network/NetworkManager.NetworkChannelBase.cs:20–636](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.NetworkChannelBase.cs#L20-L636)
- [Network/NetworkManager.ReceiveState.cs:15–98](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.ReceiveState.cs#L15-L98)
- [Network/NetworkManager.SendState.cs:15–67](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.SendState.cs#L15-L67)
- [Network/NetworkManager.TcpNetworkChannel.cs:19–290](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.TcpNetworkChannel.cs#L19-L290)
- [Network/NetworkManager.TcpWithSyncReceiveNetworkChannel.cs:19–266](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.TcpWithSyncReceiveNetworkChannel.cs#L19-L266)
- [Network/NetworkManager.cs:17–353](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.cs#L17-L353)
- [Network/NetworkMissHeartBeatEventArgs.cs:13–65](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkMissHeartBeatEventArgs.cs#L13-L65)
- [Network/Packet.cs:13–16](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/Packet.cs#L13-L16)
- [Network/ServiceType.cs:13–25](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/ServiceType.cs#L13-L25)
