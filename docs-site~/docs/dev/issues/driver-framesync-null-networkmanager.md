---
title: GameWorldDriver 在场景无 FishNet NetworkManager 时 Awake 抛 NRE（帧同步初始化）
type: bug
module: Driver/Network
status: done
found: 2026-12-13
project: HNFrameworkTest
---

## 现象

场景中没有 FishNet `NetworkManager` 时，创建挂有 `GameWorldDriver` 的 GameObject，Awake 期间抛 `NullReferenceException`：

```
NullReferenceException: Object reference not set to an instance of an object
  at HN.Framework.Unity.Capability.Network.FishNetMessageBus.StartListening()
     [FishNetMessageBus.cs:185]
  at HN.Framework.Unity.Capability.Network.FishNetMessageBus.RegisterHandler[T]()
  at HN.Framework.Unity.Capability.Network.LockstepNetworkDriver.Initialize()
     [LockstepNetworkDriver.cs:58]
  at HN.Framework.Unity.Driver.Platform.GameWorldDriver.InitializeFrameSync()
     [GameWorldDriver.cs:113]
  at HN.Framework.Unity.Driver.Platform.GameWorldDriver.Awake()
     [GameWorldDriver.cs:97]
```

根因：`FishNetMessageBus.StartListening()` 直接调用 `InstanceFinder.ClientManager.RegisterBroadcast(...)`，`InstanceFinder.ClientManager` 在 FishNet 未初始化时为 null。

## 复现步骤

1. 新建空场景（无 FishNet NetworkManager/HUD）。
2. 运行期执行 `new GameObject().AddComponent<GameWorldDriver>()`。
3. Awake 抛出上述 NRE，`World` 初始化中断；PlayMode 测试中表现为 `Unhandled log message: [Exception] NullReferenceException`。

## 期望行为

无 FishNet 实例（或网络未启动）时跳过广播订阅：`RegisterHandler` 不抛异常，`Dispose` 不因未监听而访问 `ClientManager`；`GameWorldDriver` 的 World 构造、模块注入与 Tick 不受网络环境缺失影响。

## 影响与规避

- 阻断 L1 冒烟「Driver 全链路」用例（M1）；任何不配置 FishNet 的场景/测试都会在挂 Driver 时抛异常。
- 临时规避：测试侧 `ProbeDriver` 重写 `InitializeFrameSync()` 跳过网络初始化（M1 T0004 采用，FIXME 指向本文件）。
- 疑似同类：`Dispose()` 同样在 `m_isListening` 为 true 后访问 `InstanceFinder.ClientManager`。

## 相关代码/文档

- `Runtime/HN.Framework.Unity/Capability/Network/FishNetMessageBus.cs:182-187`、`168-177`
- `Runtime/HN.Framework.Unity/Capability/Network/LockstepNetworkDriver.cs:58`
- `Runtime/HN.Framework.Unity/Driver/Platform/GameWorldDriver.cs:96-115`

## 修复记录

- 2026-12-13：FishNetMessageBus.StartListening/Dispose 增加 ClientManager 判空，提交 `97343df`；新增 EditMode 用例 FishNetMessageBusTests（2/2）；PlayMode 冒烟 Driver 全链路 4/4。
