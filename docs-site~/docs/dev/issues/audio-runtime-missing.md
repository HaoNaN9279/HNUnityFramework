---
title: Audio 模块仅有 Settings，缺少运行时播放管理器
type: incomplete
module: Audio
status: done
found: 2026-12-13
project: HNFrameworkTest
---

## 现象

`Runtime/HN.Framework.Unity/Capability/Audio/` 只有 `AudioSettings`（ScriptableObject 配置），没有 AudioManager/音源池/BGM 切换等运行时 API，项目无法通过框架播放音频。

## 复现步骤

1. 搜索 `Capability/Audio` 目录，仅 `Settings/AudioSettings.cs`。
2. 无任何 `AudioManager`、`AudioSource` 池或播放接口。

## 期望行为

提供可注入的运行时音频管理能力（播放/停止/音量/BGM 切换/并发限制），或明确标记 Audio 为未实现并从 P0–P3 已实现模块清单中移除。

## 影响与规避

测试迭代无法覆盖 Audio 运行时行为，只能验证 Settings 默认值；项目侧需自行实现音频播放。

## 相关代码/文档

- `Runtime/HN.Framework.Unity/Capability/Audio/Settings/AudioSettings.cs`

## 修复记录

- 2026-12-13：在 `feat/audio-runtime` 修复，提交 `9bf71b5`。新增 `AudioManager`（音效/3D 定位/BGM/主音量/并发限制/资源加载与释放），不修改既有接口；`Tests/HNUnityFramework.Unit.Audio.Tests/AudioManagerTests.cs` 新增 12 个 EditMode 测试，Audio 测试程序集 14/14 通过。文档见 `docs-site~/docs/guide/audio.md`。

