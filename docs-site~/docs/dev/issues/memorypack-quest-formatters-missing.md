---
title: Quest 模块 7 个 MemoryPack 序列化测试失败（生成器未启用，QuestFormatters.RegisterAll 为空）
type: bug
module: MemoryPack / Quest
status: done
found: 2026-12-13
project: HNFrameworkTest
fixed: 2026-12-13
commit: 699a79a
---

## 现象

`HN.Framework.Core.Tests` 基线 1131 条中 7 条失败，全部在 `HN.Framework.Core.Tests.Level.Logic.Quest.Serialization.QuestFormattersTests`：AchievementInstance_ClaimedState_RoundTrip、AchievementInstance_RoundTrip_PreservesData、CounterState_Completed_RoundTrip、CounterState_RoundTrip_PreservesData、QuestInstance_EmptyProgress_RoundTrips、QuestInstance_FailedState_RoundTrip、QuestInstance_RoundTrip_PreservesData。

异常：`MemoryPack.MemoryPackSerializationException : HN.Framework.Core.Level.Logic.Quest.<T> is not registered in this provider.`

## 复现步骤

1. Unity 2022.3.62f3c1 打开 HNFrameworkTest。
2. TestRunner EditMode 运行 `HN.Framework.Core.Tests`。

## 期望行为

Quest/Achievement/Counter 实例可 MemoryPack 往返。

## 影响与规避

Quest 运行时实例无法持久化；该模块测试全红，掩盖后续回归。

## 相关代码/文档

- `Runtime/HN.Framework.Core/Level/Logic/Quest/Serialization/QuestFormatters.cs`（RegisterAll 空实现）
- `Runtime/HN.Framework.Core/Level/Logic/Quest/Quest/QuestInstance.cs`、`Achievement/AchievementInstance.cs`、`Condition/CounterState.cs`
- 对照 `Runtime/HN.Framework.Core/Level/Logic/Inventory/Serialization/ItemFormatters.cs`（手写 formatter 并显式 Register）
- 反射证据：`MemoryPackFormatterProvider.GetFormatter<QuestInstance>()` 返回 `MemoryPack.ErrorMemoryPackFormatter<QuestInstance>`；`GetFormatter<ItemInstance>()` 返回 `ItemInstanceFormatter`。
- 生成器 dll 实际不存在：`Vendor/MemoryPack/` 只有 MemoryPack.Core.dll、System.Collections.Immutable.dll、System.Runtime.CompilerServices.Unsafe.dll，无 Analyzers 目录。

## 修复（699a79a）

`QuestFormatters` 手写 `QuestInstanceFormatter`、`AchievementInstanceFormatter`、`CounterStateFormatter`（按 `MemoryPackOrder` 顺序；可空 Fixed64 与 Progress 字典手写读写，不依赖 Fixed64Formatter/字典 formatter 注册），`RegisterAll()` 注册；`FormattersInitializer.RegisterAll()` 调 `QuestFormatters.RegisterAll()`；测试 `[OneTimeSetUp]` 注册。

验证：`QuestFormattersTests` 7/7；全量 EditMode 1924/1924 通过。

