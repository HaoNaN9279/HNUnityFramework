---
title: AIAgentComponentTests 7 条失败：EditMode 下 AddComponent 不触发 Awake，测试假设 Agent 已初始化
type: bug
module: AI
status: done
found: 2026-12-13
project: HNFrameworkTest
---

## 现象

`HN.Framework.Unity.Tests` 基线 708 条中 7 条失败，全部在 `Level.Logic.AI.AIAgentComponentTests`：

- `Awake_InitializesAgent`、`AutoActivate_AwakeActivatesAgent`、`GetBlackboard_ReturnsAgentBlackboard`、`GetWorldState_ReturnsAgentWorldState`、`GetPerception_ReturnsAgentPerception`：`Expected: not null`
- `Activate_SetsAgentActive`、`Deactivate_SetsAgentInactive`、`PauseAndResume_WorkCorrectly`：`System.NullReferenceException`

## 复现步骤

1. TestRunner EditMode 运行 `HN.Framework.Unity.Tests`。
2. 观察上述 7 条。

## 期望行为

测试通过；或在 EditMode 下按 Unity 生命周期事实断言。

## 根因

`AIAgentComponent.Awake()`（`Runtime/HN.Framework.Unity/Level/Logic/AI/AIAgentComponent.cs:28-45`）才创建 `_agent`。Unity 在 EditMode 中 `AddComponent` 不会调用未标 `[ExecuteInEditMode]`/`[ExecuteAlways]` 的 `Awake`，因此 SetUp 里 `AddComponent` 后 `Agent` 为 null；`Activate` 等走 `_agent?.` 静默 no-op 后解引用 `Agent.Status` 抛 NRE。测试假设了 PlayMode 语义。

## 影响与规避

AI 组件测试全红，掩盖真实回归；需改测试（显式调用初始化或改 PlayMode），不应改组件语义。

## 相关代码/文档

- `Runtime/HN.Framework.Unity/Level/Logic/AI/AIAgentComponent.cs`
- `Tests/HN.Framework.Unity.Tests/Level/Logic/AI/AIAgentComponentTests.cs:15-82`

## 修复记录

- 2026-12-13：已在 ix/test-defects 修复，提交 aa22e3；对应模块 EditMode 测试与全量 EditMode 测试通过。
