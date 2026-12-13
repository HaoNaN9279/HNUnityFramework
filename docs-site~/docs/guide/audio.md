# 音频 (Audio)

`AudioManager` 是框架提供的运行时音频服务，覆盖音效播放、BGM 切换、音量控制与并发限制。它是普通 C# 对象（非 MonoBehaviour），由调用方构造并持有，构造时在隐藏的宿主 `GameObject` 上创建音源。

## 配置

音频配置 `AudioSettings` 位于 **Project Settings → HN Unity Framework → Audio**，字段含义见[通用能力层](./capability.md#模块配置系统)：

| 字段 | 说明 |
|------|------|
| `MasterVolume` | 主音量（0–1），作为 `AudioManager` 的初始主音量 |
| `MaxConcurrentSounds` | 最大并发音效数，达到上限时停止最早播放的音效 |
| `EnableSpatialAudio` | 为 `true` 时 `PlayOneShot` 使用 3D 音源；`PlayAt` 始终使用 3D |

## 基本用法

```csharp
using HN.Framework.Unity.Capability.Audio;
using UnityEngine;

// 传入配置；也可传 null 使用默认值（MasterVolume = 1，并发 64）
AudioManager audio = new AudioManager(AudioSettings.GetOrCreateSettings());

// 加载：注入 IAssetOperator 时走资源系统，否则按 Resources 路径加载
AudioClip click = audio.LoadClip("Audio/Click");

// 播放音效（2D，受 MasterVolume 与单次 volume 共同影响）
AudioSource source = audio.PlayOneShot(click, 0.8f);

// 3D 定位音效
audio.PlayAt(click, transform.position, 1f);

// BGM：同一时间只有一条，切歌即替换当前曲目
audio.PlayBgm(music, loop: true, volume: 0.6f);
audio.StopBgm();

// 音量与停止
audio.MasterVolume = 0.5f;
audio.Stop(source);
audio.StopAll();

// 释放时销毁隐藏宿主，并释放通过 LoadClip 加载的资源
audio.Dispose();
```

## API

| 成员 | 说明 |
|------|------|
| `AudioManager(AudioSettings, IAssetOperator = null)` | 构造管理器；`settings` 为 `null` 时使用默认值 |
| `MasterVolume` | 主音量（0–1），修改后立即应用到全部音源 |
| `ActiveSoundCount` | 当前正在播放的音效数（不含 BGM） |
| `CurrentBgm` | 当前 BGM 片段，未播放时为 `null` |
| `LoadClip(string key)` | 加载 `AudioClip` 并缓存；无 `IAssetOperator` 时使用 `Resources.Load` |
| `PlayOneShot(AudioClip, float volume = 1)` | 播放一次音效，返回所用音源 |
| `PlayAt(AudioClip, Vector3, float volume = 1)` | 在指定位置播放 3D 音效 |
| `PlayBgm(AudioClip, bool loop = true, float volume = 1)` | 播放或切换 BGM |
| `StopBgm()` | 停止 BGM 并清空当前曲目 |
| `Stop(AudioSource)` | 停止指定音效 |
| `StopAll()` | 停止全部音效与 BGM |
| `Dispose()` | 停止全部播放并销毁宿主 `GameObject` |

## 并发与生命周期

- 音效池按需扩容；`ActiveSoundCount` 达到 `MaxConcurrentSounds` 后，新音效会先停掉最早播放的一条。
- BGM 使用独立音源，不占用并发音效名额。
- `AudioManager` 不接入 `GameWorldDriver`，由项目按需注入；未调用 `Dispose` 时隐藏宿主会随场景保留（PlayMode 下 `DontDestroyOnLoad`）。
- 音效自然播放结束后不会自动从 `ActiveSoundCount` 移除，需要显式 `Stop` 或 `StopAll`；池不会因此无限增长，上限仍由并发数约束。

## 测试

EditMode 测试位于 `Tests/HNUnityFramework.Unit.Audio.Tests/AudioManagerTests.cs`，使用 `AudioClip.Create` 在内存中生成片段，不依赖外部音频资源。
