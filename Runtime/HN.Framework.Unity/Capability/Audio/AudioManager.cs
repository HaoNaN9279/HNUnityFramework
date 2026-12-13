#nullable enable

using System;
using System.Collections.Generic;
using HN.Framework.Unity.Capability.Asset;
using UnityEngine;

namespace HN.Framework.Unity.Capability.Audio
{
    /// <summary>
    /// 运行时音频管理器：音效播放、BGM 切换、音量控制与并发限制。
    /// 以普通 C# 对象注入使用，构造时创建隐藏的音频宿主 <see cref="GameObject"/>。
    /// BGM 使用独立音源，不受并发音效数限制。
    /// </summary>
    public sealed class AudioManager : IDisposable
    {
        private const string HostName = "HN.AudioManager";
        private const int DefaultMaxConcurrentSounds = 64;

        private readonly GameObject m_Host;
        private readonly AudioSource m_BgmSource;
        private readonly List<AudioSource> m_Sources = new List<AudioSource>();
        private readonly List<AudioSource> m_ActiveSounds = new List<AudioSource>();
        private readonly Dictionary<AudioSource, float> m_BaseVolumes = new Dictionary<AudioSource, float>();
        private readonly Dictionary<string, AudioClip> m_LoadedClips = new Dictionary<string, AudioClip>();
        private readonly int m_MaxConcurrentSounds;
        private readonly bool m_SpatialDefault;
        private readonly IAssetOperator? m_AssetOperator;

        private float m_MasterVolume;
        private float m_BgmBaseVolume = 1f;
        private AudioClip? m_CurrentBgm;
        private bool m_Disposed;

        /// <summary>
        /// 创建一个音频管理器实例。
        /// </summary>
        /// <param name="settings">音频配置，为 <c>null</c> 时使用默认值（主音量 1、并发 64）。</param>
        /// <param name="assetOperator">资源操作器，传入后 <see cref="LoadClip"/> 走资源系统，否则使用 Resources。</param>
        public AudioManager(AudioSettings? settings = null, IAssetOperator? assetOperator = null)
        {
            m_MasterVolume = settings != null ? Mathf.Clamp01(settings.MasterVolume) : 1f;
            m_MaxConcurrentSounds = settings != null
                ? Mathf.Max(1, settings.MaxConcurrentSounds)
                : DefaultMaxConcurrentSounds;
            m_SpatialDefault = settings != null && settings.EnableSpatialAudio;
            m_AssetOperator = assetOperator;

            m_Host = new GameObject(HostName);
            m_Host.hideFlags = HideFlags.HideAndDontSave;

            if (Application.isPlaying)
            {
                UnityEngine.Object.DontDestroyOnLoad(m_Host);
            }

            m_BgmSource = CreateSource();
            m_BgmSource.loop = true;
        }

        /// <summary>
        /// 主音量（0-1）。修改后立即应用到全部音源。
        /// </summary>
        public float MasterVolume
        {
            get => m_MasterVolume;
            set
            {
                m_MasterVolume = Mathf.Clamp01(value);

                foreach (var source in m_Sources)
                {
                    ApplyVolume(source);
                }
            }
        }

        /// <summary>
        /// 当前正在播放的音效数（不含 BGM）。
        /// </summary>
        public int ActiveSoundCount => m_ActiveSounds.Count;

        /// <summary>
        /// 当前 BGM 片段，未播放时为 <c>null</c>。
        /// </summary>
        public AudioClip? CurrentBgm => m_CurrentBgm;

        /// <summary>
        /// 加载音频片段并缓存。加载的资源在 <see cref="Dispose"/> 时统一释放。
        /// </summary>
        /// <param name="key">资源键或 Resources 路径。</param>
        /// <returns>加载到的片段，加载失败时返回 <c>null</c>。</returns>
        /// <exception cref="ArgumentException">资源键为空。</exception>
        public AudioClip? LoadClip(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("资源键不能为空。", nameof(key));
            }

            if (m_LoadedClips.TryGetValue(key, out var cached))
            {
                return cached;
            }

            var asset = m_AssetOperator != null
                ? m_AssetOperator.LoadAsset(key)
                : Resources.Load<AudioClip>(key);

            if (asset is not AudioClip clip)
            {
                return null;
            }

            m_LoadedClips[key] = clip;
            return clip;
        }

        /// <summary>
        /// 播放一次音效。
        /// </summary>
        /// <param name="clip">要播放的片段。</param>
        /// <param name="volume">单次播放音量（0-1），与主音量相乘。</param>
        /// <returns>播放入口使用的音源。</returns>
        /// <exception cref="ArgumentNullException">片段为空。</exception>
        public AudioSource PlayOneShot(AudioClip clip, float volume = 1f)
        {
            return PlayInternal(clip, volume, null, false);
        }

        /// <summary>
        /// 在指定位置播放一次 3D 音效。
        /// </summary>
        /// <param name="clip">要播放的片段。</param>
        /// <param name="position">世界坐标位置。</param>
        /// <param name="volume">单次播放音量（0-1），与主音量相乘。</param>
        /// <returns>播放入口使用的音源。</returns>
        /// <exception cref="ArgumentNullException">片段为空。</exception>
        public AudioSource PlayAt(AudioClip clip, Vector3 position, float volume = 1f)
        {
            return PlayInternal(clip, volume, position, true);
        }

        /// <summary>
        /// 播放或切换 BGM。
        /// </summary>
        /// <param name="clip">BGM 片段。</param>
        /// <param name="loop">是否循环。</param>
        /// <param name="volume">BGM 音量（0-1），与主音量相乘。</param>
        /// <exception cref="ArgumentNullException">片段为空。</exception>
        public void PlayBgm(AudioClip clip, bool loop = true, float volume = 1f)
        {
            if (clip == null)
            {
                throw new ArgumentNullException(nameof(clip));
            }

            m_BgmBaseVolume = Mathf.Clamp01(volume);
            m_BgmSource.clip = clip;
            m_BgmSource.loop = loop;
            m_BgmSource.spatialBlend = 0f;
            m_BgmSource.transform.position = Vector3.zero;
            ApplyVolume(m_BgmSource);
            m_BgmSource.Play();
            m_CurrentBgm = clip;
        }

        /// <summary>
        /// 停止 BGM 并清空当前曲目。
        /// </summary>
        public void StopBgm()
        {
            m_BgmSource.Stop();
            m_BgmSource.clip = null;
            m_CurrentBgm = null;
        }

        /// <summary>
        /// 停止指定音效。
        /// </summary>
        /// <param name="source">要停止的音源。</param>
        public void Stop(AudioSource source)
        {
            if (source == null)
            {
                return;
            }

            source.Stop();
            source.clip = null;
            m_ActiveSounds.Remove(source);
        }

        /// <summary>
        /// 停止全部音效与 BGM。
        /// </summary>
        public void StopAll()
        {
            var active = new List<AudioSource>(m_ActiveSounds);
            foreach (var source in active)
            {
                Stop(source);
            }

            StopBgm();
        }

        /// <summary>
        /// 停止全部播放、释放经 <see cref="LoadClip"/> 加载的资源并销毁宿主对象。
        /// </summary>
        public void Dispose()
        {
            if (m_Disposed)
            {
                return;
            }

            m_Disposed = true;

            StopAll();

            if (m_AssetOperator != null)
            {
                foreach (var clip in m_LoadedClips.Values)
                {
                    if (clip != null)
                    {
                        m_AssetOperator.ReleaseAsset(clip);
                    }
                }
            }

            m_LoadedClips.Clear();
            m_ActiveSounds.Clear();
            m_BaseVolumes.Clear();
            m_Sources.Clear();

            if (m_Host != null)
            {
                UnityEngine.Object.DestroyImmediate(m_Host);
            }
        }

        private AudioSource PlayInternal(AudioClip clip, float volume, Vector3? position, bool spatial)
        {
            if (clip == null)
            {
                throw new ArgumentNullException(nameof(clip));
            }

            if (m_ActiveSounds.Count >= m_MaxConcurrentSounds)
            {
                Stop(m_ActiveSounds[0]);
            }

            var source = RentSource();
            source.clip = clip;
            source.loop = false;
            source.spatialBlend = spatial || m_SpatialDefault ? 1f : 0f;

            if (position.HasValue)
            {
                source.transform.position = position.Value;
            }

            m_BaseVolumes[source] = Mathf.Clamp01(volume);
            ApplyVolume(source);
            source.Play();
            m_ActiveSounds.Add(source);
            return source;
        }

        private AudioSource RentSource()
        {
            foreach (var source in m_Sources)
            {
                if (source.clip == null && !source.isPlaying)
                {
                    return source;
                }
            }

            return CreateSource();
        }

        private AudioSource CreateSource()
        {
            var source = m_Host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            m_BaseVolumes[source] = 1f;
            m_Sources.Add(source);
            return source;
        }

        private void ApplyVolume(AudioSource source)
        {
            if (!m_BaseVolumes.TryGetValue(source, out var baseVolume))
            {
                baseVolume = 1f;
            }

            source.volume = m_MasterVolume * baseVolume;
        }
    }
}
