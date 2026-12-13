---
title: PredictionIntegrationTests.cs 中文注释存在非法 UTF-8 字节
type: bug
module: Test
status: done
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

## 修复

分支 `fix/test-file-utf8`，提交 `54bde8b4c65f834069d1e65a2c63019723616ce8`（`fix: 修复 PredictionIntegrationTests 中文注释 UTF-8 编码`）。

实际损坏形态与初判不同：文件大部分已是合法 UTF-8，仅 36 个中文字符的末字节连同紧随的 1 个字节（换行、空格或 `<`）被替换为 `?`，GB18030 严格解码同样失败。按损坏字符从上一版合法 blob（`2f18c04`）逐字重建注释，保留后续 `&lt;`/`&gt;` 反转义；校验：严格 UTF-8 读取通过、`U+FFFD` 为 0、非注释代码行 208 行与修复前完全一致。Unity MCP `RunTests`（EditMode，`HN.Framework.Unity.Tests`）707/707 通过。
