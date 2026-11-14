using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.Skinning;
using NUnit.Framework;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// GPU（双四元数）蒙皮共享约定的测试：缓冲布局、双四元数打包、LOD 分流与管线变体。
    /// </summary>
    [TestFixture]
    public class AnimationGpuSkinningTests
    {
        #region 双四元数打包

        [Test]
        public void PackDualQuaternions_MatchesFromRotationTranslation()
        {
            double angle = System.Math.PI / 2d;
            var rotation = new AnimationQuaternion(0d, System.Math.Sin(angle / 2d), 0d, System.Math.Cos(angle / 2d));
            var translation = new AnimationVector(1d, 2d, 3d);

            var destination = new float[AnimationGpuSkinning.FloatsPerDualQuaternion];
            bool packed = AnimationGpuSkinning.PackDualQuaternions(
                new[] { rotation },
                new[] { translation },
                destination,
                1);

            Assert.That(packed, Is.True);

            AnimationDualQuaternion expected = AnimationDualQuaternion.FromRotationTranslation(rotation, translation);
            Assert.That(destination[0], Is.EqualTo((float)expected.Real.X).Within(1e-6f));
            Assert.That(destination[1], Is.EqualTo((float)expected.Real.Y).Within(1e-6f));
            Assert.That(destination[2], Is.EqualTo((float)expected.Real.Z).Within(1e-6f));
            Assert.That(destination[3], Is.EqualTo((float)expected.Real.W).Within(1e-6f));
            Assert.That(destination[4], Is.EqualTo((float)expected.Dual.X).Within(1e-6f));
            Assert.That(destination[5], Is.EqualTo((float)expected.Dual.Y).Within(1e-6f));
            Assert.That(destination[6], Is.EqualTo((float)expected.Dual.Z).Within(1e-6f));
            Assert.That(destination[7], Is.EqualTo((float)expected.Dual.W).Within(1e-6f));
        }

        [Test]
        public void PackDualQuaternions_PacksMultipleBonesSequentially()
        {
            var rotations = new[] { AnimationQuaternion.Identity, AnimationQuaternion.Identity };
            var translations = new[] { new AnimationVector(0d, 0d, 0d), new AnimationVector(5d, 0d, 0d) };
            var destination = new float[2 * AnimationGpuSkinning.FloatsPerDualQuaternion];

            Assert.That(AnimationGpuSkinning.PackDualQuaternions(rotations, translations, destination, 2), Is.True);
            Assert.That(destination[3], Is.EqualTo(1f).Within(1e-6f));
            Assert.That(destination[AnimationGpuSkinning.FloatsPerDualQuaternion + 3], Is.EqualTo(1f).Within(1e-6f));
            Assert.That(destination[AnimationGpuSkinning.FloatsPerDualQuaternion + 4], Is.EqualTo(2.5f).Within(1e-6f));
        }

        [Test]
        public void PackDualQuaternions_ReturnsFalse_WhenBufferTooSmall()
        {
            var destination = new float[4];
            bool packed = AnimationGpuSkinning.PackDualQuaternions(
                new[] { AnimationQuaternion.Identity },
                new[] { AnimationVector.Zero },
                destination,
                1);

            Assert.That(packed, Is.False);
        }

        #endregion

        #region LOD 分流

        [Test]
        public void ShouldDeform_RespectsLevelCeiling()
        {
            Assert.That(AnimationGpuSkinning.ShouldDeform(AnimationLodLevel.Full, AnimationLodLevel.Reduced, true), Is.True);
            Assert.That(AnimationGpuSkinning.ShouldDeform(AnimationLodLevel.Reduced, AnimationLodLevel.Reduced, true), Is.True);
            Assert.That(AnimationGpuSkinning.ShouldDeform(AnimationLodLevel.Simplified, AnimationLodLevel.Reduced, true), Is.False);
            Assert.That(AnimationGpuSkinning.ShouldDeform(AnimationLodLevel.Culled, AnimationLodLevel.Reduced, true), Is.False);
        }

        [Test]
        public void ShouldDeform_RequiresComputeSupport()
        {
            Assert.That(AnimationGpuSkinning.ShouldDeform(AnimationLodLevel.Full, AnimationLodLevel.Full, false), Is.False);
        }

        [Test]
        public void ShouldFallbackToCpu_OnlyWhenNotCulled()
        {
            Assert.That(AnimationGpuSkinning.ShouldFallbackToCpu(AnimationLodLevel.Simplified, AnimationLodLevel.Reduced, true), Is.True);
            Assert.That(AnimationGpuSkinning.ShouldFallbackToCpu(AnimationLodLevel.Full, AnimationLodLevel.Reduced, false), Is.True);
            Assert.That(AnimationGpuSkinning.ShouldFallbackToCpu(AnimationLodLevel.Culled, AnimationLodLevel.Reduced, true), Is.False);
            Assert.That(AnimationGpuSkinning.ShouldFallbackToCpu(AnimationLodLevel.Reduced, AnimationLodLevel.Reduced, true), Is.False);
        }

        [Test]
        public void GetDispatchGroups_RoundsUpByThreadGroupSize()
        {
            Assert.That(AnimationGpuSkinning.GetDispatchGroups(0), Is.EqualTo(0));
            Assert.That(AnimationGpuSkinning.GetDispatchGroups(1), Is.EqualTo(1));
            Assert.That(AnimationGpuSkinning.GetDispatchGroups(AnimationGpuSkinning.ThreadGroupSize), Is.EqualTo(1));
            Assert.That(AnimationGpuSkinning.GetDispatchGroups(AnimationGpuSkinning.ThreadGroupSize + 1), Is.EqualTo(2));
        }

        #endregion

        #region 顶点影响写入

        [Test]
        public void WriteVertexInfluences_NormalizesWeights()
        {
            var indices = new int[AnimationGpuSkinning.IndicesPerVertex];
            var weights = new float[AnimationGpuSkinning.WeightsPerVertex];

            int count = AnimationGpuSkinning.WriteVertexInfluences(0, 1, 0, 0, 1f, 1f, 0f, 0f, indices, weights, 0);

            Assert.That(count, Is.EqualTo(2));
            Assert.That(indices[0], Is.EqualTo(0));
            Assert.That(indices[1], Is.EqualTo(1));
            Assert.That(weights[0], Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(weights[1], Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(weights[2], Is.EqualTo(0f));
        }

        [Test]
        public void WriteVertexInfluences_ZeroWeights_ReturnsZero()
        {
            var indices = new int[AnimationGpuSkinning.IndicesPerVertex];
            var weights = new float[AnimationGpuSkinning.WeightsPerVertex];

            int count = AnimationGpuSkinning.WriteVertexInfluences(3, 2, 1, 0, 0f, 0f, 0f, 0f, indices, weights, 0);

            Assert.That(count, Is.EqualTo(0));
            Assert.That(weights[0], Is.EqualTo(0f));
        }

        [Test]
        public void WriteVertexInfluences_WritesIntoRequestedVertexSlot()
        {
            var indices = new int[AnimationGpuSkinning.IndicesPerVertex * 2];
            var weights = new float[AnimationGpuSkinning.WeightsPerVertex * 2];

            AnimationGpuSkinning.WriteVertexInfluences(7, 0, 0, 0, 1f, 0f, 0f, 0f, indices, weights, 1);

            Assert.That(indices[AnimationGpuSkinning.IndicesPerVertex], Is.EqualTo(7));
            Assert.That(weights[AnimationGpuSkinning.WeightsPerVertex], Is.EqualTo(1f));
        }

        #endregion

        #region 骨骼 LOD 权重屏蔽

        [Test]
        public void MaskDisabledBones_ZeroesDisabledBonesAndRenormalizes()
        {
            int[] indices = { 0, 1, 0, 0 };
            float[] weights = { 0.6f, 0.4f, 0f, 0f };
            float[] output = new float[4];
            var boneEnabled = new[] { true, false };

            int masked = AnimationGpuSkinning.MaskDisabledBones(indices, weights, boneEnabled, 1, output);

            Assert.That(masked, Is.EqualTo(1));
            Assert.That(output[0], Is.EqualTo(1f).Within(1e-6f));
            Assert.That(output[1], Is.EqualTo(0f));
        }

        [Test]
        public void MaskDisabledBones_AllMasked_KeepsFirstInfluenceRigid()
        {
            int[] indices = { 3, 0, 0, 0 };
            float[] weights = { 1f, 0f, 0f, 0f };
            float[] output = new float[4];
            var boneEnabled = new[] { true, true, true, false };

            int masked = AnimationGpuSkinning.MaskDisabledBones(indices, weights, boneEnabled, 1, output);

            Assert.That(masked, Is.EqualTo(1));
            Assert.That(output[0], Is.EqualTo(1f).Within(1e-6f));
        }

        [Test]
        public void MaskDisabledBones_KeepsEnabledWeightsNormalized()
        {
            int[] indices = { 0, 1, 2, 0 };
            float[] weights = { 0.2f, 0.3f, 0.5f, 0f };
            float[] output = new float[4];
            var boneEnabled = new[] { true, true, false };

            AnimationGpuSkinning.MaskDisabledBones(indices, weights, boneEnabled, 1, output);

            Assert.That(output[0] + output[1] + output[2] + output[3], Is.EqualTo(1f).Within(1e-5f));
            Assert.That(output[2], Is.EqualTo(0f));
            Assert.That(output[0], Is.EqualTo(0.4f).Within(1e-6f));
            Assert.That(output[1], Is.EqualTo(0.6f).Within(1e-6f));
        }

        [Test]
        public void MaskDisabledBones_ReturnsZero_WhenNothingMasked()
        {
            int[] indices = { 0, 0, 0, 0 };
            float[] weights = { 1f, 0f, 0f, 0f };
            float[] output = new float[4];
            var boneEnabled = new[] { true };

            int masked = AnimationGpuSkinning.MaskDisabledBones(indices, weights, boneEnabled, 1, output);

            Assert.That(masked, Is.EqualTo(0));
            Assert.That(output[0], Is.EqualTo(1f).Within(1e-6f));
        }

        #endregion
        #region 渲染管线变体

        [Test]
        public void GetPipelineVariant_DetectsUrpAndHdrp()
        {
            Assert.That(AnimationGpuSkinning.GetPipelineVariant(null), Is.EqualTo(AnimationGpuSkinning.BuiltinPipelineKeyword));
            Assert.That(AnimationGpuSkinning.GetPipelineVariant(string.Empty), Is.EqualTo(AnimationGpuSkinning.BuiltinPipelineKeyword));
            Assert.That(
                AnimationGpuSkinning.GetPipelineVariant("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset"),
                Is.EqualTo(AnimationGpuSkinning.UrpPipelineKeyword));
            Assert.That(
                AnimationGpuSkinning.GetPipelineVariant("UnityEngine.Rendering.HighDefinition.HDRenderPipelineAsset"),
                Is.EqualTo(AnimationGpuSkinning.HdrpPipelineKeyword));
            Assert.That(
                AnimationGpuSkinning.GetPipelineVariant("UnityEngine.Rendering.HighDefinition.HDRenderPipelineAsset"),
                Is.EqualTo(AnimationGpuSkinning.HdrpPipelineKeyword));
        }

        [Test]
        public void GetPipelineVariant_FallsBackToBuiltinForUnknown()
        {
            Assert.That(
                AnimationGpuSkinning.GetPipelineVariant("Some.Custom.PipelineAsset"),
                Is.EqualTo(AnimationGpuSkinning.BuiltinPipelineKeyword));
        }

        #endregion
    }
}
