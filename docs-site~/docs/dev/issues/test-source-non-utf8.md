---
title: 4 个 C# 文件与 package.json 非 UTF-8 编码，工具读取失败/中文乱码
type: bug
module: Build
status: done
found: 2026-12-13
project: HNFrameworkTest
---

## 现象

框架内 4 个 .cs 文件不是合法 UTF-8（含非法字节序列），read 等按 UTF-8 读取的工具直接报 `invalid UTF-8 text`；`package.json` 的 description 以乱码显示。

文件：
- `Runtime/HN.Framework.Unity/Capability/Network/NetworkEntityView.cs`
- `Runtime/HN.Framework.Unity/Vendor/XLua/LuaEnv.cs`
- `Tests/HN.Framework.Core.Tests/Level/Logic/Combat/Attribute/AttributeSetTests.cs`
- `Tests/HN.Framework.Unity.Tests/Network/Prediction/PredictionIntegrationTests.cs`

## 复现步骤

用严格 UTF-8 解码扫描 `packages/HNUnityFramework` 下 .cs 文件（共 1685 个，4 个失败）。

## 期望行为

全部源码 UTF-8（建议无 BOM），中文注释正常显示。

## 影响与规避

编辑/检索工具报错，注释内容不可读；怀疑是历史转码或 GBK 混入。

## 相关代码/文档

见上列文件。

## 修复记录

- 2026-12-13：已在 ix/test-defects 修复，提交 aa22e3；对应模块 EditMode 测试与全量 EditMode 测试通过。
