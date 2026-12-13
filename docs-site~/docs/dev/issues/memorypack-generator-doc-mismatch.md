---
title: 文档声称 Vendor/MemoryPack/Analyzers 下存放 MemoryPack.Generator.dll，实际不存在
type: doc
module: MemoryPack
status: open
found: 2026-12-13
project: HNFrameworkTest
---

## 现象

`架构~/开发优先级.md:70` 与 `docs-site~/docs/guide/serialize.md:287` 记载 `MemoryPack.Generator.dll` 置于 `Vendor/MemoryPack/Analyzers/`，但该目录及 dll 不存在；`Vendor/MemoryPack/` 仅 3 个 dll。

## 复现步骤

`Get-ChildItem packages/HNUnityFramework/Runtime/HN.Framework.Core/Vendor/MemoryPack -Recurse -File`：MemoryPack.Core.dll、System.Collections.Immutable.dll、System.Runtime.CompilerServices.Unsafe.dll。

## 期望行为

文档与仓库内容一致；若生成器已移除，文档写明当前只用手写 formatter。

## 影响与规避

Quest 模块据此假设源生成器可用（见 memorypack-quest-formatters-missing.md），产生 7 条失败。

## 相关代码/文档

- `架构~/开发优先级.md:70`
- `docs-site~/docs/guide/serialize.md:287`
- `Runtime/HN.Framework.Core/Vendor/MemoryPack/`
