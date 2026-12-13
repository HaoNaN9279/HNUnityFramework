---
title: IStorageProvider 只有接口没有运行时实现，Quest/存档功能无法落地
type: incomplete
module: Storage
status: done
found: 2026-12-13
project: HNFrameworkTest
---

## 现象

`Runtime/HN.Framework.Core/Capability/Storage/IStorageProvider.cs` 定义了 `Save/Load/Delete` 接口，但框架内没有任何实现类。`QuestManager` 构造函数接受 `IStorageProvider?`，不传则只保留内存进度；测试项目与框架都没有可注入的存档实现，QA 无法验证「重启后进度保留」「断线恢复」这类路径。

## 复现步骤

1. 在框架 Runtime 全目录搜索 `: IStorageProvider` / `IStorageProvider?` 的实现。
2. 只找到接口定义与 `QuestManager` 的可选参数，无具体类。
3. 测试项目 `Assets/` 下同样没有实现。

## 期望行为

框架提供一个可替换的默认实现（例如本地 JSON/二进制文件存档 + 路径策略），或在不提供实现时明确抛 `NotSupportedException` 并记录日志，而不是静默丢失持久化语义。

## 影响与规避

- 影响：存档相关测试只能覆盖内存路径；`QuestManager` 的持久化接入没有验收依据。
- 规避：M2 测试先只覆盖内存 Quest 进度，不补实现；由用户确认后单开任务。

## 相关代码/文档

- `packages/HNUnityFramework/Runtime/HN.Framework.Core/Capability/Storage/IStorageProvider.cs`
- `packages/HNUnityFramework/Runtime/HN.Framework.Core/Level/Logic/Quest/QuestManager.cs`
- `Runtime/HN.Framework.Core/Capability/Storage/MemoryStorageProvider.cs`
- `Runtime/HN.Framework.Core/Capability/Storage/FileStorageProvider.cs`
- `Tests/HNUnityFramework.Unit.PlatformAdapters.Tests/StorageTests.cs`

## 修复

提交 `0542322`（分支 `feat/storage-runtime`）：

- 新增 `MemoryStorageProvider`：进程内字典实现，适合测试与临时数据。
- 新增 `FileStorageProvider`：每个键对应根目录下的 UTF-8 文件，根目录由调用方传入；键名经 `Uri.EscapeDataString` 转义，避免路径逃逸。
- 接口签名不变，仅补充 XML 文档；补全 `docs-site~/docs/guide/capability.md` 与 `core.md` 的用法说明。
- 新增 `StorageTests`（15 条），覆盖读写覆盖、删除、缺键返回 null、参数校验、跨实例持久化与路径安全；`HNUnityFramework.Unit.PlatformAdapters.Tests` EditMode 31/31 通过。
- 遗留：`QuestManager.SaveProgress/LoadProgress` 仍为 TODO，序列化逻辑不在本 issue 范围。
