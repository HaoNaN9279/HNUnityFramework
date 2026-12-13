---
title: BuffSystem 移除 Buff 时不回滚 ApplyEffects 施加的 Modifier
type: bug
module: Combat
status: open
found: 2026-12-13
project: HNFrameworkTest
---

## 现象

`BuffSystem<TId>` 应用带 `ApplyEffects` 的 Buff 后，`RemoveBuff` 或到期移除只触发事件与 RemoveEffects，不回滚 ApplyEffects 施加的 `AttributeModifier`，目标属性值永久保留加成。

## 复现步骤

1. `AttributeSet` HP=100，Buff `ApplyEffects` 为 `Duration` 效果 + `Modifier(Add, 25)`。
2. `BuffSystem.ApplyBuff` 后 HP=125。
3. `BuffSystem.RemoveBuff(handle, ...)` 后 HP 仍为 125；到期 `Tick` 同样不回滚。
4. `BuffStackRule.Single` 覆盖旧 Buff 时，旧 Modifier 同样残留，叠加后数值继续增长。

证据：项目测试 `Assets/Tests/Unit/SubsystemA/BuffSystemTests.cs` 的 `RemoveBuff_RollsBackApplyEffectsModifiers`（因缺陷标记 Inconclusive）。

## 期望行为

移除/到期/覆盖 Buff 时回滚其 ApplyEffects 产生的 Modifier，属性恢复。

## 影响与规避

所有依赖 Buff 增减属性的项目数值会随 Buff 次数漂移；规避方式只能是项目侧自行记录并移除 Modifier。

## 相关代码/文档

- `Runtime/HN.Framework.Core/Level/Logic/Combat/Buff/BuffSystem.cs`：`UnapplyModifierEffects` 为空实现（注释称“实际在 RemoveBuff 中通过 RemoveEffects 处理”，但未实现）；`RemoveBuffInternal` 未调用 `EffectPipeline.RemoveEffect`。
- `BuffStackRule.Single` 覆盖旧 Buff 路径同样受影响。
