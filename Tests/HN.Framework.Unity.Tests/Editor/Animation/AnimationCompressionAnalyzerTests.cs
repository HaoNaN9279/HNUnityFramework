using System;
using HN.Framework.Editor.Animation.Compression;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Editor.Animation
{
    /// <summary>
    /// 片段压缩质检测试（文档 18：关键帧减少 + 体积/误差评估）。
    /// </summary>
    [TestFixture]
    public class AnimationCompressionAnalyzerTests
    {
        private AnimationClip _clip;

        [SetUp]
        public void SetUp()
        {
            _clip = new AnimationClip { frameRate = 30f };
        }

        [TearDown]
        public void TearDown()
        {
            if (_clip != null)
            {
                UnityEngine.Object.DestroyImmediate(_clip);
            }
        }

        [Test]
        public void Analyze_NullClip_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => AnimationCompressionAnalyzer.Analyze(null));
        }

        [Test]
        public void Analyze_EmptyClip_ReturnsZeroReport()
        {
            AnimationCompressionReport report = AnimationCompressionAnalyzer.Analyze(_clip);

            Assert.That(report.CurveCount, Is.EqualTo(0));
            Assert.That(report.RawKeyCount, Is.EqualTo(0));
            Assert.That(report.EstimatedBytes, Is.EqualTo(0));
        }

        [Test]
        public void Analyze_LinearCurve_ReducesToEndpoints()
        {
            AnimationUtility.SetEditorCurve(_clip,
                EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "localPosition.x"),
                AnimationCurve.Linear(0f, 0f, 1f, 10f));

            AnimationCompressionReport report = AnimationCompressionAnalyzer.Analyze(_clip);

            Assert.That(report.CurveCount, Is.EqualTo(1));
            Assert.That(report.RawKeyCount, Is.GreaterThan(2));
            Assert.That(report.ReducedKeyCount, Is.LessThanOrEqualTo(2));
            Assert.That(report.KeyRatio, Is.LessThan(0.5d));
            Assert.That(report.MaxError, Is.LessThan(1e-3d));
        }

        [Test]
        public void Analyze_BumpyCurve_KeepsMoreKeysThanLinear()
        {
            var curve = new AnimationCurve();
            for (int i = 0; i <= 20; i++)
            {
                float t = i / 20f;
                curve.AddKey(t, Mathf.Sin(t * 8f));
            }

            AnimationUtility.SetEditorCurve(_clip,
                EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "localPosition.y"), curve);

            var settings = new HN.Framework.Core.Level.Logic.Animation.Compression.AnimationCompressionSettings
            {
                PositionTolerance = 0.05d,
            };
            AnimationCompressionReport report = AnimationCompressionAnalyzer.Analyze(_clip, settings);

            Assert.That(report.CurveCount, Is.EqualTo(1));
            Assert.That(report.ReducedKeyCount, Is.GreaterThan(2));
            Assert.That(report.ReducedKeyCount, Is.LessThan(report.RawKeyCount));
            Assert.That(report.EstimatedBytes, Is.GreaterThan(0));
            Assert.That(report.AverageError, Is.GreaterThanOrEqualTo(0d));
        }

        [Test]
        public void Analyze_MultipleCurves_AggregatesCounts()
        {
            AnimationUtility.SetEditorCurve(_clip,
                EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "localPosition.x"),
                AnimationCurve.Linear(0f, 0f, 1f, 1f));
            AnimationUtility.SetEditorCurve(_clip,
                EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "localPosition.z"),
                AnimationCurve.Linear(0f, 1f, 1f, 0f));

            AnimationCompressionReport report = AnimationCompressionAnalyzer.Analyze(_clip);

            Assert.That(report.CurveCount, Is.EqualTo(2));
            Assert.That(report.RawKeyCount, Is.GreaterThan(4));
            Assert.That(report.EstimatedBytes, Is.GreaterThanOrEqualTo(2 * (2 * 2 + 12)));
        }
    }
}
