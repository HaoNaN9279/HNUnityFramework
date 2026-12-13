using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using FrameworkAudioSettings = HN.Framework.Unity.Capability.Audio.AudioSettings;

namespace HN.FrameworkTest.Tests.Unit.Audio
{
    /// <summary>
    /// AudioSettings 默认值与序列化字段测试。
    /// </summary>
    [TestFixture]
    public class AudioSettingsTests
    {
        private FrameworkAudioSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<FrameworkAudioSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_settings);
        }

        [Test]
        public void Defaults_MatchDesign()
        {
            Assert.That(_settings.MasterVolume, Is.EqualTo(1.0f));
            Assert.That(_settings.MaxConcurrentSounds, Is.EqualTo(64));
            Assert.That(_settings.EnableSpatialAudio, Is.False);
        }

        [Test]
        public void SerializedFields_RoundTripThroughProperties()
        {
            var serialized = new SerializedObject(_settings);
            serialized.FindProperty("m_MasterVolume").floatValue = 0.5f;
            serialized.FindProperty("m_MaxConcurrentSounds").intValue = 16;
            serialized.FindProperty("m_EnableSpatialAudio").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(_settings.MasterVolume, Is.EqualTo(0.5f));
            Assert.That(_settings.MaxConcurrentSounds, Is.EqualTo(16));
            Assert.That(_settings.EnableSpatialAudio, Is.True);
        }
    }
}
