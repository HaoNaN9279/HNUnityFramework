using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.Psd;
using HN.Framework.Core.Level.Logic.Animation.Skinning;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// DQ 蒙皮与 PSD 权重计算的单元测试。
    /// </summary>
    [TestFixture]
    public class AnimationSkinningTests
    {
        #region 对偶四元数

        [Test]
        public void DualQuaternion_Identity_KeepsPoint()
        {
            AnimationVector result = AnimationDualQuaternion.TransformPoint(
                AnimationDualQuaternion.Identity,
                new AnimationVector(1d, 2d, 3d));

            Assert.That(result.X, Is.EqualTo(1d).Within(1e-9d));
            Assert.That(result.Y, Is.EqualTo(2d).Within(1e-9d));
            Assert.That(result.Z, Is.EqualTo(3d).Within(1e-9d));
        }

        [Test]
        public void DualQuaternion_FromRotation_TranslatesPoint()
        {
            AnimationDualQuaternion transform = AnimationDualQuaternion.FromRotationTranslation(
                AnimationQuaternion.Identity,
                new AnimationVector(5d, 0d, 0d));

            AnimationVector result = AnimationDualQuaternion.TransformPoint(transform, new AnimationVector(0d, 1d, 0d));

            Assert.That(result.X, Is.EqualTo(5d).Within(1e-9d));
            Assert.That(result.Y, Is.EqualTo(1d).Within(1e-9d));
        }

        [Test]
        public void DualQuaternion_FromRotation_RotatesPoint()
        {
            AnimationDualQuaternion transform = AnimationDualQuaternion.FromRotationTranslation(
                AnimationQuaternion.AngleAxis(System.Math.PI * 0.5d, AnimationVector.Up),
                AnimationVector.Zero);

            AnimationVector result = AnimationDualQuaternion.TransformPoint(transform, AnimationVector.Forward);

            Assert.That(result.X, Is.EqualTo(1d).Within(1e-9d));
            Assert.That(result.Z, Is.EqualTo(0d).Within(1e-9d));
        }

        [Test]
        public void DualQuaternion_Blend_SingleBoneMatchesBoneTransform()
        {
            var rotations = new[] { AnimationQuaternion.AngleAxis(System.Math.PI * 0.5d, AnimationVector.Up) };
            var translations = new[] { new AnimationVector(0d, 0d, 2d) };
            var boneIndices = new[] { 0 };
            var weights = new[] { 1d };

            bool ok = AnimationDualQuaternion.TryBlend(rotations, translations, boneIndices, weights, 0, 1, out AnimationDualQuaternion blend);
            AnimationVector result = AnimationDualQuaternion.TransformPoint(blend, AnimationVector.Zero);

            Assert.That(ok, Is.True);
            Assert.That(result.X, Is.EqualTo(0d).Within(1e-9d));
            Assert.That(result.Z, Is.EqualTo(2d).Within(1e-9d));
        }

        [Test]
        public void DualQuaternion_Blend_ZeroWeights_Fails()
        {
            var rotations = new[] { AnimationQuaternion.Identity, AnimationQuaternion.Identity };
            var translations = new[] { AnimationVector.Zero, AnimationVector.One };
            var boneIndices = new[] { 0, 1 };
            var weights = new[] { 0d, 0d };

            bool ok = AnimationDualQuaternion.TryBlend(rotations, translations, boneIndices, weights, 0, 2, out _);

            Assert.That(ok, Is.False);
        }

        #endregion

        #region 蒙皮

        [Test]
        public void SkinTransform_IdentityPose_IsIdentity()
        {
            var bind = new AnimationSkinBindData
            {
                BindTranslation = new AnimationVector(1d, 0d, 0d),
                BindRotation = AnimationQuaternion.Identity,
                BoneTranslation = new AnimationVector(1d, 0d, 0d),
                BoneRotation = AnimationQuaternion.Identity,
            };

            AnimationSkinner.ComputeSkinTransform(bind, out AnimationQuaternion rotation, out AnimationVector translation);

            Assert.That(rotation.W, Is.EqualTo(1d).Within(1e-9d));
            Assert.That(translation.Magnitude, Is.EqualTo(0d).Within(1e-9d));
        }

        [Test]
        public void SkinTransform_TranslatedBone_ProducesOffset()
        {
            var bind = new AnimationSkinBindData
            {
                BindTranslation = AnimationVector.Zero,
                BindRotation = AnimationQuaternion.Identity,
                BoneTranslation = new AnimationVector(0d, 0d, 3d),
                BoneRotation = AnimationQuaternion.Identity,
            };

            AnimationSkinner.ComputeSkinTransform(bind, out _, out AnimationVector translation);

            Assert.That(translation.Z, Is.EqualTo(3d).Within(1e-9d));
        }

        [Test]
        public void SkinLbs_SingleInfluence_MatchesTransform()
        {
            var restPositions = new[] { AnimationVector.Zero };
            var boneIndices = new[] { 0, 0, 0, 0 };
            var weights = new[] { 1d, 0d, 0d, 0d };
            var rotations = new[] { AnimationQuaternion.Identity };
            var translations = new[] { new AnimationVector(0d, 1d, 0d) };
            var output = new AnimationVector[1];

            AnimationSkinner.SkinLbs(restPositions, null, boneIndices, weights, AnimationSkinner.MaxInfluences, rotations, translations, output);

            Assert.That(output[0].Y, Is.EqualTo(1d).Within(1e-9d));
        }

        [Test]
        public void SkinDualQuaternion_NoInfluence_KeepsRestPosition()
        {
            var restPositions = new[] { new AnimationVector(2d, 0d, 0d) };
            var boneIndices = new[] { 0, 0, 0, 0 };
            var weights = new[] { 0d, 0d, 0d, 0d };
            var rotations = new[] { AnimationQuaternion.Identity };
            var translations = new[] { AnimationVector.Zero };
            var output = new AnimationVector[1];

            AnimationSkinner.SkinDualQuaternion(restPositions, null, boneIndices, weights, AnimationSkinner.MaxInfluences, rotations, translations, output);

            Assert.That(output[0].X, Is.EqualTo(2d).Within(1e-9d));
        }

        [Test]
        public void SkinDualQuaternion_TwoBones_BlendKeepsMidpoint()
        {
            var restPositions = new[] { AnimationVector.Zero };
            var boneIndices = new[] { 0, 1, 0, 0 };
            var weights = new[] { 0.5d, 0.5d, 0d, 0d };
            var rotations = new[] { AnimationQuaternion.Identity, AnimationQuaternion.Identity };
            var translations = new[] { new AnimationVector(-2d, 0d, 0d), new AnimationVector(2d, 0d, 0d) };
            var output = new AnimationVector[1];

            AnimationSkinner.SkinDualQuaternion(restPositions, null, boneIndices, weights, AnimationSkinner.MaxInfluences, rotations, translations, output);

            Assert.That(output[0].X, Is.EqualTo(0d).Within(1e-9d));
        }

        [Test]
        public void ApplyCorrectiveDelta_ScalesAndAdds()
        {
            var positions = new[] { AnimationVector.Zero };
            var deltas = new[] { new AnimationVector(0d, 2d, 0d) };

            AnimationSkinner.ApplyCorrectiveDelta(positions, deltas, 0.5d);

            Assert.That(positions[0].Y, Is.EqualTo(1d).Within(1e-9d));
        }

        #endregion

        #region PSD 权重

        private static PsdConfig CreatePsdConfig()
        {
            var config = new PsdConfig { Hash = AnimationHash.Compute("psd"), Name = "psd" };

            var interpolator = new PsdInterpolator
            {
                Hash = AnimationHash.Compute("elbow"),
                DriverJoints = new[] { 0 },
                Radius = 1d,
            };
            interpolator.AddKey(new[] { 0d }, new[] { 0d });
            interpolator.AddKey(new[] { 90d }, new[] { 1d });
            config.Interpolators.Add(interpolator);

            config.CorrectiveShapes.Add(new CorrectiveShape
            {
                InterpolatorIndex = 0,
                BlendShapeIndex = 3,
                Scale = 0.8d,
                Threshold = 0.1d,
            });

            return config;
        }

        [Test]
        public void ComputeShapeWeights_AtKeyPose_ActivatesShape()
        {
            PsdConfig config = CreatePsdConfig();
            var weights = new double[1];

            PsdEvaluator.ComputeShapeWeights(config, new[] { 90d }, weights);

            Assert.That(weights[0], Is.GreaterThan(0.7d));
            Assert.That(weights[0], Is.LessThanOrEqualTo(1d));
        }

        [Test]
        public void ComputeShapeWeights_BetweenKeys_KeepsNormalizedBlend()
        {
            PsdConfig config = CreatePsdConfig();
            var weights = new double[1];

            PsdEvaluator.ComputeShapeWeights(config, new[] { 45d }, weights);

            Assert.That(weights[0], Is.GreaterThan(0.1d));
            Assert.That(weights[0], Is.LessThan(0.9d));
        }

        [Test]
        public void ComputeShapeWeights_InvalidInterpolator_IsIgnored()
        {
            PsdConfig config = CreatePsdConfig();
            config.CorrectiveShapes.Clear();
            config.CorrectiveShapes.Add(new CorrectiveShape { InterpolatorIndex = 5, BlendShapeIndex = 1, Scale = 1d });
            var weights = new double[1];

            PsdEvaluator.ComputeShapeWeights(config, new[] { 90d }, weights);

            Assert.That(weights[0], Is.EqualTo(0d));
        }

        #endregion
    }
}
