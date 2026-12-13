---
title: PredictionIntegrationTests.cs 中文注释存在非法 UTF-8 字节
type: bug
module: Test
status: open
found: 2026-12-13
project: HNFrameworkTest
---

## 现象

`Tests/HN.Framework.Unity.Tests/Network/Prediction/PredictionIntegrationTests.cs` 中约 72 处中文注释的 UTF-8 字节损坏（`。` 被写成 `�?` 并吞掉换行），按 UTF-8 读取会报非法字节；不影响编译与测试（707/707 通过）。

## 复现步骤

1. 用 UTF-8 读取该文件（编辑器或 `read` 工具）。
2. 中文注释处出现替换字符与错位换行。

## 期望行为

文件为合法 UTF-8，中文注释完整。

## 影响与规避

仅影响阅读与工具处理；编译、测试不受影响。规避：用 GBK 解码查看。

## 相关代码/文档

- `Tests/HN.Framework.Unity.Tests/Network/Prediction/PredictionIntegrationTests.cs`
