using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation.Facial;
using NUnit.Framework;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// 能量口型分析器测试（文档 24：ILipSyncAnalyzer 默认实现）。
    /// </summary>
    [TestFixture]
    public class AnimationFacialLipSyncTests
    {
        private const int SampleRate = 8000;

        [Test]
        public void Analyze_Silence_ProducesNoEvents()
        {
            var analyzer = new EnergyLipSyncAnalyzer();
            var events = new List<VisemeEvent>();

            analyzer.Analyze(new double[SampleRate / 2], SampleRate, events);

            Assert.That(events.Count, Is.EqualTo(0));
        }

        [Test]
        public void Analyze_LowFrequencyMapsToOpenVowel()
        {
            var analyzer = new EnergyLipSyncAnalyzer();
            var events = new List<VisemeEvent>();

            analyzer.Analyze(CreateSine(100d, 0.5d, 0.2d), SampleRate, events);

            Assert.That(events.Count, Is.GreaterThan(0));
            Assert.That(events[0].Viseme, Is.EqualTo(Viseme.Aa));
            Assert.That(events[0].Time, Is.EqualTo(0d).Within(1e-9));
        }

        [Test]
        public void Analyze_MidFrequencyMapsToRoundedVowel()
        {
            var analyzer = new EnergyLipSyncAnalyzer();
            var events = new List<VisemeEvent>();

            analyzer.Analyze(CreateSine(1000d, 0.5d, 0.2d), SampleRate, events);

            Assert.That(events.Count, Is.GreaterThan(0));
            Assert.That(events[0].Viseme, Is.EqualTo(Viseme.Oh));
        }

        [Test]
        public void Analyze_HighFrequencyMapsToClosedVowel()
        {
            var analyzer = new EnergyLipSyncAnalyzer();
            var events = new List<VisemeEvent>();

            analyzer.Analyze(CreateSine(2000d, 0.5d, 0.2d), SampleRate, events);

            Assert.That(events.Count, Is.GreaterThan(0));
            Assert.That(events[0].Viseme, Is.EqualTo(Viseme.Ee));
        }

        [Test]
        public void Analyze_WeightScalesWithEnergy()
        {
            var analyzer = new EnergyLipSyncAnalyzer();
            var quiet = new List<VisemeEvent>();
            var loud = new List<VisemeEvent>();

            analyzer.Analyze(CreateSine(100d, 0.1d, 0.2d), SampleRate, quiet);
            analyzer.Analyze(CreateSine(100d, 0.6d, 0.2d), SampleRate, loud);

            Assert.That(quiet.Count, Is.GreaterThan(0));
            Assert.That(loud.Count, Is.GreaterThan(0));
            Assert.That(loud[0].Weight, Is.GreaterThan(quiet[0].Weight));
            Assert.That(loud[0].Weight, Is.LessThanOrEqualTo(1d));
        }

        [Test]
        public void Analyze_EmptyInput_IsIgnored()
        {
            var analyzer = new EnergyLipSyncAnalyzer();
            var events = new List<VisemeEvent>();

            Assert.DoesNotThrow(() => analyzer.Analyze(null, SampleRate, events));
            Assert.DoesNotThrow(() => analyzer.Analyze(Array.Empty<double>(), SampleRate, events));
            Assert.That(events.Count, Is.EqualTo(0));
        }

        private static double[] CreateSine(double frequency, double amplitude, double seconds)
        {
            int count = (int)(SampleRate * seconds);
            var samples = new double[count];
            for (int i = 0; i < count; i++)
            {
                samples[i] = amplitude * System.Math.Sin(2d * System.Math.PI * frequency * i / SampleRate);
            }

            return samples;
        }
    }
}
