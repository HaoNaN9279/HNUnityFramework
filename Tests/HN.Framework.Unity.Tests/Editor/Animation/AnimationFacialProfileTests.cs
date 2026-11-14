using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Facial;
using HN.Framework.Editor.Animation.Facial;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Editor.Animation
{
    /// <summary>
    /// 面部配置资产测试（文档 24）。
    /// </summary>
    [TestFixture]
    public class AnimationFacialProfileTests
    {
        private AnimationFacialProfile _profile;

        [SetUp]
        public void SetUp()
        {
            _profile = ScriptableObject.CreateInstance<AnimationFacialProfile>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_profile != null)
            {
                Object.DestroyImmediate(_profile);
            }
        }

        private static Dictionary<string, int> Shapes()
        {
            return new Dictionary<string, int>
            {
                { "Mouth_A", 0 },
                { "Mouth_Smile", 1 },
                { "Eye_Blink", 2 },
            };
        }

        [Test]
        public void BuildExpressions_MapsNamesToIndices()
        {
            AnimationFacialProfile.ExpressionEntry entry = _profile.AddExpression("Smile");
            entry.BlendShapeNames = new[] { "Mouth_Smile" };
            entry.Weights = new[] { 0.8f };

            List<FacialExpression> expressions = _profile.BuildExpressions(Shapes());

            Assert.That(expressions.Count, Is.EqualTo(1));
            Assert.That(expressions[0].Name, Is.EqualTo("Smile"));
            Assert.That(expressions[0].Hash, Is.EqualTo(AnimationHash.Compute("Smile")));
            Assert.That(expressions[0].BlendShapeWeights[1], Is.EqualTo(0.8d).Within(1e-6));
        }

        [Test]
        public void BuildExpressions_SkipsUnknownBlendShape()
        {
            AnimationFacialProfile.ExpressionEntry entry = _profile.AddExpression("Odd");
            entry.BlendShapeNames = new[] { "Missing", "Mouth_A" };
            entry.Weights = new[] { 1f, 0.4f };

            List<FacialExpression> expressions = _profile.BuildExpressions(Shapes());

            Assert.That(expressions[0].BlendShapeWeights.Count, Is.EqualTo(1));
            Assert.That(expressions[0].BlendShapeWeights.ContainsKey(0), Is.True);
        }

        [Test]
        public void BuildVisemeMap_UsesConfiguredWeight()
        {
            _profile.AddViseme();
            _profile.Visemes[0].Viseme = Viseme.Oh;
            _profile.Visemes[0].BlendShapeName = "Mouth_A";
            _profile.Visemes[0].Weight = 0.7f;

            VisemeMap map = _profile.BuildVisemeMap(new Dictionary<string, int> { { "Mouth_A", 0 } });

            Assert.That(map.Map.ContainsKey(Viseme.Oh), Is.True);
            Assert.That(map.Map[Viseme.Oh][0], Is.EqualTo(0.7d).Within(1e-6));
        }

        [Test]
        public void BuildVisemeMap_SkipsUnknownBlendShape()
        {
            _profile.AddViseme();
            _profile.Visemes[0].BlendShapeName = "Unknown";

            VisemeMap map = _profile.BuildVisemeMap(new Dictionary<string, int> { { "Mouth_A", 0 } });

            Assert.That(map.Map.Count, Is.EqualTo(0));
        }

        [Test]
        public void BuildVisemeEvents_SortsByTime()
        {
            _profile.AddAnnotation();
            _profile.AddAnnotation();
            _profile.Annotations[0].Time = 0.5f;
            _profile.Annotations[0].Viseme = Viseme.Oh;
            _profile.Annotations[1].Time = 0.1f;
            _profile.Annotations[1].Viseme = Viseme.Aa;

            List<VisemeEvent> events = _profile.BuildVisemeEvents();

            Assert.That(events.Count, Is.EqualTo(2));
            Assert.That(events[0].Time, Is.EqualTo(0.1d).Within(1e-6));
            Assert.That(events[0].Viseme, Is.EqualTo(Viseme.Aa));
            Assert.That(events[1].Time, Is.EqualTo(0.5d).Within(1e-6));
        }

        [Test]
        public void BuildVisemeEvents_SkipsNegativeTime()
        {
            _profile.AddAnnotation();
            _profile.Annotations[0].Time = -1f;

            Assert.That(_profile.BuildVisemeEvents().Count, Is.EqualTo(0));
        }

        [Test]
        public void Validate_ReportsDuplicateExpressionName()
        {
            _profile.AddExpression("Smile");
            _profile.AddExpression("Smile");

            List<string> issues = _profile.Validate();

            Assert.That(issues.Exists(i => i.Contains("重名")), Is.True);
        }

        [Test]
        public void Validate_ReportsWeightMismatch()
        {
            AnimationFacialProfile.ExpressionEntry entry = _profile.AddExpression("Bad");
            entry.BlendShapeNames = new[] { "Mouth_A" };
            entry.Weights = new float[0];

            List<string> issues = _profile.Validate();

            Assert.That(issues.Exists(i => i.Contains("数量不一致")), Is.True);
        }

        [Test]
        public void Validate_ValidProfile_HasNoIssues()
        {
            AnimationFacialProfile.ExpressionEntry entry = _profile.AddExpression("Smile");
            entry.BlendShapeNames = new[] { "Mouth_Smile" };
            entry.Weights = new[] { 1f };

            Assert.That(_profile.Validate().Count, Is.EqualTo(0));
        }

        [Test]
        public void RemoveExpression_ShrinksList()
        {
            _profile.AddExpression("A");
            _profile.AddExpression("B");

            Assert.That(_profile.RemoveExpression(0), Is.True);
            Assert.That(_profile.Expressions.Count, Is.EqualTo(1));
            Assert.That(_profile.Expressions[0].Name, Is.EqualTo("B"));
            Assert.That(_profile.RemoveExpression(5), Is.False);
        }
    }
}
