using System;
using System.Collections.Generic;
using HN.Framework.Unity.Capability.Asset;
using HN.Framework.Unity.Capability.Audio;
using HN.Framework.Unity.Driver.Platform;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using FrameworkAudioSettings = HN.Framework.Unity.Capability.Audio.AudioSettings;
using Object = UnityEngine.Object;

namespace HN.FrameworkTest.Tests.Unit.Audio
{
    /// <summary>
    /// AudioManager 运行时行为测试：音效播放、停止、音量、BGM 切换、并发限制与资源加载。
    /// 音频片段在内存中生成，不依赖外部音频资源。
    /// </summary>
    [TestFixture]
    public class AudioManagerTests
    {
        private const int SampleRate = 44100;

        private readonly List<Object> _temporaryObjects = new List<Object>();

        private FrameworkAudioSettings _settings;
        private AudioManager _manager;
        private AudioClip _clip;
        private AudioClip _otherClip;

        [SetUp]
        public void SetUp()
        {
            _settings = NewSettings();
            _manager = new AudioManager(_settings);
            _clip = CreateClip("test-clip");
            _otherClip = CreateClip("test-clip-2");
        }

        [TearDown]
        public void TearDown()
        {
            _manager?.Dispose();

            if (_settings != null)
            {
                Object.DestroyImmediate(_settings);
            }

            foreach (var temporary in _temporaryObjects)
            {
                if (temporary != null)
                {
                    Object.DestroyImmediate(temporary);
                }
            }

            _temporaryObjects.Clear();
        }

        [Test]
        public void Ctor_NullSettings_UsesDefaults()
        {
            using (var manager = new AudioManager(null))
            {
                Assert.That(manager.MasterVolume, Is.EqualTo(1f));
                Assert.That(manager.ActiveSoundCount, Is.EqualTo(0));
                Assert.That(manager.CurrentBgm, Is.Null);
            }
        }

        [Test]
        public void Ctor_ReadsMasterVolumeAndSpatialFromSettings()
        {
            var settings = NewSettings(0.35f, 8, true);

            using (var manager = new AudioManager(settings))
            {
                Assert.That(manager.MasterVolume, Is.EqualTo(0.35f));

                var source = manager.PlayOneShot(_clip, 1f);

                Assert.That(source.spatialBlend, Is.EqualTo(1f));
            }
        }

        [Test]
        public void PlayOneShot_StartsSoundAndAppliesVolume()
        {
            var source = _manager.PlayOneShot(_clip, 0.5f);

            Assert.That(source, Is.Not.Null);
            Assert.That(source.clip, Is.SameAs(_clip));
            Assert.That(source.volume, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(_manager.ActiveSoundCount, Is.EqualTo(1));
        }

        [Test]
        public void PlayOneShot_NullClip_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _manager.PlayOneShot(null));
        }

        [Test]
        public void PlayOneShot_AtConcurrencyLimit_RecyclesOldestSource()
        {
            var settings = NewSettings(1f, 2, false);

            using (var manager = new AudioManager(settings))
            {
                var first = manager.PlayOneShot(_clip);
                var second = manager.PlayOneShot(_clip);
                var third = manager.PlayOneShot(_clip);

                Assert.That(manager.ActiveSoundCount, Is.EqualTo(2));
                Assert.That(third, Is.SameAs(first));
                Assert.That(second.clip, Is.SameAs(_clip));
            }
        }

        [Test]
        public void Stop_RemovesActiveSound()
        {
            var source = _manager.PlayOneShot(_clip);

            _manager.Stop(source);

            Assert.That(_manager.ActiveSoundCount, Is.EqualTo(0));
            Assert.That(source.clip, Is.Null);
        }

        [Test]
        public void MasterVolume_ClampsAndAppliesToExistingSources()
        {
            var source = _manager.PlayOneShot(_clip, 0.8f);

            _manager.MasterVolume = 0.5f;
            Assert.That(source.volume, Is.EqualTo(0.4f).Within(0.0001f));

            _manager.MasterVolume = 2f;
            Assert.That(_manager.MasterVolume, Is.EqualTo(1f));
            Assert.That(source.volume, Is.EqualTo(0.8f).Within(0.0001f));

            _manager.MasterVolume = -1f;
            Assert.That(_manager.MasterVolume, Is.EqualTo(0f));
            Assert.That(source.volume, Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void PlayBgm_SetsCurrentAndSwitchReplaces()
        {
            _manager.PlayBgm(_clip, loop: true, volume: 0.6f);

            Assert.That(_manager.CurrentBgm, Is.SameAs(_clip));

            _manager.PlayBgm(_otherClip);

            Assert.That(_manager.CurrentBgm, Is.SameAs(_otherClip));
            Assert.That(_manager.ActiveSoundCount, Is.EqualTo(0));
        }

        [Test]
        public void StopBgm_ClearsCurrent()
        {
            _manager.PlayBgm(_clip);

            _manager.StopBgm();

            Assert.That(_manager.CurrentBgm, Is.Null);
        }

        [Test]
        public void StopAll_StopsSoundsAndBgm()
        {
            _manager.PlayOneShot(_clip);
            _manager.PlayBgm(_otherClip);

            _manager.StopAll();

            Assert.That(_manager.ActiveSoundCount, Is.EqualTo(0));
            Assert.That(_manager.CurrentBgm, Is.Null);
        }

        [Test]
        public void PlayAt_UsesSpatialSourceAtPosition()
        {
            var position = new Vector3(1f, 2f, 3f);

            var source = _manager.PlayAt(_clip, position, 0.5f);

            Assert.That(source.spatialBlend, Is.EqualTo(1f));
            Assert.That(source.transform.position, Is.EqualTo(position));
            Assert.That(source.volume, Is.EqualTo(0.5f).Within(0.0001f));
        }

        [Test]
        public void LoadClip_UsesAssetOperatorAndCachesReleasedOnDispose()
        {
            var settings = NewSettings();
            var assetOperator = new FakeAssetOperator { Asset = _clip };

            using (var manager = new AudioManager(settings, assetOperator))
            {
                var first = manager.LoadClip("Audio/Test");
                var second = manager.LoadClip("Audio/Test");

                Assert.That(first, Is.SameAs(_clip));
                Assert.That(second, Is.SameAs(_clip));
                Assert.That(assetOperator.LoadCount, Is.EqualTo(1));
            }

            Assert.That(assetOperator.Released, Is.SameAs(_clip));
        }

        private FrameworkAudioSettings NewSettings(
            float masterVolume = 1f,
            int maxConcurrentSounds = 64,
            bool enableSpatialAudio = false)
        {
            var settings = ScriptableObject.CreateInstance<FrameworkAudioSettings>();
            var serialized = new SerializedObject(settings);
            serialized.FindProperty("m_MasterVolume").floatValue = masterVolume;
            serialized.FindProperty("m_MaxConcurrentSounds").intValue = maxConcurrentSounds;
            serialized.FindProperty("m_EnableSpatialAudio").boolValue = enableSpatialAudio;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            _temporaryObjects.Add(settings);
            return settings;
        }

        private static AudioClip CreateClip(string name)
        {
            return AudioClip.Create(name, SampleRate, 1, SampleRate, false);
        }

        private sealed class FakeAssetOperator : IAssetOperator
        {
            public Object Asset { get; set; }

            public int LoadCount { get; private set; }

            public Object Released { get; private set; }

            public Object LoadAsset(string name)
            {
                LoadCount++;
                return Asset;
            }

            public AsyncLoadHandle LoadAssetAsync<T>(string name) where T : Object
            {
                throw new NotSupportedException();
            }

            public void ReleaseAsset(Object asset)
            {
                Released = asset;
            }
        }
    }
}
