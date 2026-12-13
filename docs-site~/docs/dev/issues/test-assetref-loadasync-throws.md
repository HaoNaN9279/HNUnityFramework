---
title: AddressableResolverTests 用同步 Throws 断言 async 方法，永远捕获不到异常
type: bug
module: Sheet
status: done
found: 2026-12-13
project: HNFrameworkTest
---

## 现象

`Capability.Sheet.AddressableResolverTests.LoadAssetAsync_InvalidRef_ThrowsInvalidOperationException` 失败：`Expected InvalidOperationException, But was: no exception thrown`（AddressableResolverTests.cs:21）。

## 复现步骤

TestRunner EditMode 运行 `Capability.Sheet.AddressableResolverTests`。

## 期望行为

断言 async 方法的异常：测试改为 `async Task` + `Assert.ThrowsAsync<InvalidOperationException>(async () => await invalidRef.LoadAssetAsync<UnityEngine.Object>())`。

## 根因

`AssetRefExtensions.LoadAssetAsync<T>` 是 `async Task<T>`（`Runtime/HN.Framework.Unity/Capability/Sheet/AssetRefExtensions.cs:25-32`），方法体内的 `throw` 进入返回的 Task；`Assert.That(() => invalidRef.LoadAssetAsync<...>(), Throws.InvalidOperationException)` 拿到 Task 即返回，不会等待。

## 影响与规避

误报失败；实现行为正确。

## 相关代码/文档

- `Tests/HN.Framework.Unity.Tests/Capability/Sheet/AddressableResolverTests.cs:17-24`
- `Runtime/HN.Framework.Unity/Capability/Sheet/AssetRefExtensions.cs:25-32`

## 修复记录

- 2026-12-13：已在 ix/test-defects 修复，提交 aa22e3；对应模块 EditMode 测试与全量 EditMode 测试通过。
