---
title: PredictionIntegrationTests 期望未启动时 TickRate=0，实现直接返回 TimeManager.TickRate(30)
type: bug
module: Prediction
status: open
found: 2026-12-13
project: HNFrameworkTest
---

## 现象

`Network.Prediction.PredictionIntegrationTests.GetNetworkTickInfo_NotRunning_ReturnsDefaults` 失败：`TickRate should be 0 when network is not running. Expected: 0 But was: 30`（PredictionIntegrationTests.cs:249）。

## 复现步骤

TestRunner EditMode 运行 `Network.Prediction.PredictionIntegrationTests`。

## 期望行为

二选一并写清语义：未启动时返回 (0,0,0)，或测试改为断言 FishNet 默认 TickRate。

## 根因

`PredictionManagerAdapter.GetNetworkTickInfo()`（`Runtime/HN.Framework.Unity/Capability/Network/Prediction/PredictionManagerAdapter.cs:143-146`）无条件返回 `m_timeManager.TickRate`；新建 TimeManager 默认 TickRate=30。测试期望未启动时归零，实现未做运行状态判断。

## 影响与规避

测试与实现契约不一致，需产品/设计确认语义后改一侧。

## 相关代码/文档

- `Runtime/HN.Framework.Unity/Capability/Network/Prediction/PredictionManagerAdapter.cs:143-146`
- `Tests/HN.Framework.Unity.Tests/Network/Prediction/PredictionIntegrationTests.cs:232-250`
