using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Editor.Animation.Rig;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Editor.Animation
{
    /// <summary>
    /// 闈欐€侀噸瀹氬悜鐑樼剻娴嬭瘯锛堟枃妗?17锛夈€?    /// </summary>
    [TestFixture]
    public class AnimationRetargetBakeTests
    {
        private static readonly List<Object> Created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < Created.Count; i++)
            {
                if (Created[i] != null)
                {
                    Object.DestroyImmediate(Created[i]);
                }
            }

            Created.Clear();
        }

        private static AnimationClip CreateSourceClip()
        {
            var clip = new AnimationClip { name = "source", frameRate = 30f };
            Created.Add(clip);

            // 0s: 0掳锛?s: 90掳 缁?Y
            var yCurve = new AnimationCurve();
            yCurve.AddKey(0f, 0f);
            yCurve.AddKey(1f, Mathf.Sin(Mathf.PI / 4f));
            var wCurve = new AnimationCurve();
            wCurve.AddKey(0f, 1f);
            wCurve.AddKey(1f, Mathf.Cos(Mathf.PI / 4f));

            clip.SetCurve("Src/Hips", typeof(Transform), "m_LocalRotation.y", yCurve);
            clip.SetCurve("Src/Hips", typeof(Transform), "m_LocalRotation.w", wCurve);
            return clip;
        }

        [Test]
        public void Bake_WritesCurvesOnTargetPath()
        {
            AnimationClip source = CreateSourceClip();
            AnimationClip baked = AnimationRetargetBakeUtility.Bake(new RetargetBakeRequest
            {
                SourceClip = source,
                SourceBonePaths = new[] { "Src/Hips" },
                TargetBonePaths = new[] { "Dst/Hips" },
                SourcePose = new[] { AnimationQuaternion.Identity },
                TargetPose = new[] { AnimationQuaternion.Identity },
                SampleRate = 30f,
            });
            Created.Add(baked);

            Assert.That(baked, Is.Not.Null);
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(baked);
            Assert.That(bindings.Length, Is.GreaterThan(0));

            bool hasTargetPath = false;
            for (int i = 0; i < bindings.Length; i++)
            {
                if (bindings[i].path == "Dst/Hips")
                {
                    hasTargetPath = true;
                    break;
                }
            }

            Assert.That(hasTargetPath, Is.True);
        }

        [Test]
        public void Bake_PreservesRotationAngle()
        {
            AnimationClip source = CreateSourceClip();
            AnimationClip baked = AnimationRetargetBakeUtility.Bake(new RetargetBakeRequest
            {
                SourceClip = source,
                SourceBonePaths = new[] { "Src/Hips" },
                TargetBonePaths = new[] { "Dst/Hips" },
                SourcePose = new[] { AnimationQuaternion.Identity },
                TargetPose = new[] { AnimationQuaternion.Identity },
                SampleRate = 30f,
            });
            Created.Add(baked);

            AnimationCurve y = AnimationUtility.GetEditorCurve(baked,
                EditorCurveBinding.FloatCurve("Dst/Hips", typeof(Transform), "m_LocalRotation.y"));
            AnimationCurve w = AnimationUtility.GetEditorCurve(baked,
                EditorCurveBinding.FloatCurve("Dst/Hips", typeof(Transform), "m_LocalRotation.w"));

            Assert.That(y, Is.Not.Null);
            Assert.That(w, Is.Not.Null);

            var rotation = new Quaternion(0f, y.Evaluate(1f), 0f, w.Evaluate(1f));
            Assert.That(Quaternion.Angle(Quaternion.identity, rotation), Is.EqualTo(90f).Within(0.5f));
        }

        [Test]
        public void Bake_MismatchedPathCounts_ReturnsNull()
        {
            AnimationClip source = CreateSourceClip();
            AnimationClip baked = AnimationRetargetBakeUtility.Bake(new RetargetBakeRequest
            {
                SourceClip = source,
                SourceBonePaths = new[] { "Src/Hips", "Src/Spine" },
                TargetBonePaths = new[] { "Dst/Hips" },
                SourcePose = new[] { AnimationQuaternion.Identity },
                TargetPose = new[] { AnimationQuaternion.Identity },
            });

            Assert.That(baked, Is.Null);
        }

        [Test]
        public void Bake_NullRequest_ReturnsNull()
        {
            Assert.That(AnimationRetargetBakeUtility.Bake(null), Is.Null);
        }
    }
}
