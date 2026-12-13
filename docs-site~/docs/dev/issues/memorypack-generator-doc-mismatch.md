---
title: 文档声称 Vendor/MemoryPack/Analyzers 下存放 MemoryPack.Generator.dll，实际不存在
type: doc
module: MemoryPack
status: done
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

## 修复

2026-12-13 文档修正，提交 d6abcfb（分支 `docs/memorypack-generator`）：

- `serialize.md`：重写“Source Generator 限制”段——生成器已在 38a62cf（2026-10-08，IL2CPP IL1999 修复）随 vendored 源码移除，Vendor 目录仅 `MemoryPack.Core.dll` 等 3 个 DLL、无 `Analyzers/`；示例改为手写 `MemoryPackFormatter<T>` + 注册；初始化链补 `QuestFormatters.RegisterAll()`，注明 `ItemFormatters.RegisterAll()` 未接入。
- `quest.md`：改为 `QuestFormatters` 手写实现，Quest*Def 无格式化器、不能直接序列化。
- `graph.md` / 架构文档：`GraphData` 实际使用 `GraphDataSerializer` 自定义二进制格式，纠正“MemoryPack 源生成”表述。
