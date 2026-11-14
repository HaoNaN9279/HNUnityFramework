using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Montage;
using HN.Framework.Core.Level.Logic.Animation.Sync;
using HN.Framework.Core.Level.Logic.Animation.Warping;
using HN.Framework.Editor.Animation.Timeline;
using NUnit.Framework;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Editor.Animation
{
    /// <summary>
    /// 时间轴标注资产测试（文档 13/14/15 的 Editor 标注工具）。
    /// </summary>
    [TestFixture]
    public class AnimationTimelineAnnotationTests
    {
        private AnimationTimelineAnnotationAsset _asset;

        [SetUp]
        public void SetUp()
        {
            _asset = ScriptableObject.CreateInstance<AnimationTimelineAnnotationAsset>();
            _asset.StateName = "attack";
        }

        [TearDown]
        public void TearDown()
        {
            if (_asset != null)
            {
                Object.DestroyImmediate(_asset);
            }
        }

        [Test]
        public void BuildSyncEntry_SortsMarkersAndHashesState()
        {
            _asset.AddMarker("late", 0.8, AnimationSyncSemantic.FootPlantRight);
            _asset.AddMarker("early", 0.2, AnimationSyncSemantic.FootPlantLeft);

            AnimationSyncClipEntry entry = _asset.BuildSyncEntry(1.5);

            Assert.That(entry.StateHash, Is.EqualTo(AnimationHash.Compute("attack")));
            Assert.That(entry.Duration, Is.EqualTo(1.5));
            Assert.That(entry.Markers.Count, Is.EqualTo(2));
            Assert.That(entry.Markers[0].NormalizedTime, Is.LessThan(entry.Markers[1].NormalizedTime));
            Assert.That(entry.Markers[0].Semantic, Is.EqualTo(AnimationSyncSemantic.FootPlantLeft));
        }

        [Test]
        public void BuildMontageDef_MapsNotifiesToHashes()
        {
            _asset.AddNotify("hit", 0.5, "heavy", true);
            _asset.AddNotify("land", 0.9, null, false);

            AnimationMontageDef def = _asset.BuildMontageDef(1.0, AnimationMontageSlot.UpperBody, 5);

            Assert.That(def.Slot, Is.EqualTo(AnimationMontageSlot.UpperBody));
            Assert.That(def.Priority, Is.EqualTo(5));
            Assert.That(def.Notifies.Count, Is.EqualTo(2));
            Assert.That(def.Notifies[0].EventHash, Is.EqualTo(AnimationHash.Compute("hit")));
            Assert.That(def.Notifies[0].Payload, Is.EqualTo("heavy"));
            Assert.That(def.Notifies[1].OncePerPlay, Is.False);
        }

        [Test]
        public void BuildWarpingDef_SortsWindows()
        {
            _asset.AddWarpWindow(0.6, 0.9, AnimationWarpType.Rotation);
            _asset.AddWarpWindow(0.1, 0.3, AnimationWarpType.Translation);

            MotionWarpingDef def = _asset.BuildWarpingDef();

            Assert.That(def.Windows.Count, Is.EqualTo(2));
            Assert.That(def.Windows[0].StartNormalizedTime, Is.EqualTo(0.1).Within(1e-4));
            Assert.That(def.Windows[0].Type, Is.EqualTo(AnimationWarpType.Translation));
        }

        [Test]
        public void Validate_EmptyAsset_Passes()
        {
            List<string> problems = _asset.Validate();

            Assert.That(problems, Is.Empty);
        }

        [Test]
        public void Validate_OverlappingWindows_ReportsProblem()
        {
            _asset.AddWarpWindow(0.2, 0.6);
            _asset.AddWarpWindow(0.5, 0.8);

            List<string> problems = _asset.Validate();

            Assert.That(problems, Has.Some.Contains("重叠"));
        }

        [Test]
        public void Validate_InvertedWindow_ReportsProblem()
        {
            _asset.AddWarpWindow(0.7, 0.3);

            List<string> problems = _asset.Validate();

            Assert.That(problems, Has.Some.Contains("结束时间必须大于开始时间"));
        }

        [Test]
        public void Validate_DuplicateSemanticMarker_ReportsProblem()
        {
            _asset.AddMarker("leftA", 0.5, AnimationSyncSemantic.FootPlantLeft);
            _asset.AddMarker("leftB", 0.5, AnimationSyncSemantic.FootPlantLeft);

            List<string> problems = _asset.Validate();

            Assert.That(problems, Has.Some.Contains("重复"));
        }

        [Test]
        public void RemoveEntries_Works()
        {
            _asset.AddMarker("m", 0.5, AnimationSyncSemantic.Custom);
            _asset.AddNotify("n", 0.5);
            _asset.AddWarpWindow(0.1, 0.2);

            Assert.That(_asset.RemoveMarker(0), Is.True);
            Assert.That(_asset.RemoveNotify(0), Is.True);
            Assert.That(_asset.RemoveWarpWindow(0), Is.True);
            Assert.That(_asset.RemoveMarker(0), Is.False);
            Assert.That(_asset.Markers.Count, Is.EqualTo(0));
        }
    }
}
