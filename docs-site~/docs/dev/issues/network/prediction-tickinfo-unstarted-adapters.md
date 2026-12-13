---
title: 两个 Prediction 适配器的 GetNetworkTickInfo 未判断未启动状态
type: incomplete
module: Prediction
status: done
found: 2026-12-13
project: HNFrameworkTest
---

## 现象

`PredictionManagerAdapter.GetNetworkTickInfo()` 已在未启动时返回 `(0,0,0)`（aaa22e3），但同语义的两个入口未处理：`FishNetNetworkManager.GetNetworkTickInfo` 与 `PredictedNetworkEntityView.GetNetworkTickInfo` 在未启动时仍返回默认 TickRate 值。

## 复现步骤

1. 新建未启动的网络管理器，调用上述两个入口。
2. 观察返回值非零。

## 期望行为

与 `PredictionManagerAdapter` 一致：未启动返回 `(0,0,0)`，运行中返回真实值。

## 影响与规避

调用方在未启动阶段拿到误导性的 tick 信息；当前仅 `PredictionManagerAdapter` 有测试覆盖。

## 相关代码/文档

- `Runtime/HN.Framework.Unity/Capability/Network/Prediction/PredictionManagerAdapter.cs`（已修，aaa22e3）
- `Runtime/HN.Framework.Unity/Capability/Network/` 下 `FishNetNetworkManager`、`PredictedNetworkEntityView`
- 统一判断抽到 `PredictionManagerAdapter.IsNetworkRunning(NetworkManager)`（internal），三个入口复用；未启动判断为 `NetworkManager` 为空或 server/client 均未启动。
- 修复提交：`08b4a0e`（`fix/prediction-tickinfo-adapters`，基于 `test/readiness-integration`）；验证：EditMode `HN.Framework.Unity.Tests` 709/709 通过（2026-12-13）。
