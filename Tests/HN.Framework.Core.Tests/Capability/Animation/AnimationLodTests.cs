using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Lod;
using HN.Framework.Core.Level.Logic.Animation.Rig;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// LOD 计算与 IK 数学解算的单元测试。
    /// </summary>
    [TestFixture]
    public class AnimationLodTests
    {
        #region ScreenPercent / Visibility

        [Test]
        public void ScreenPercent_MatchesFormula()
        {
            // radius=1, distance=10, fov=60° → 1 / (10·tan30°) ≈ 0.1732
            double percent = AnimationLodCalculator.ScreenPercent(1d, 10d, System.Math.PI / 3d);

            Assert.That(percent, Is.EqualTo(0.1732d).Within(1e-4d));
        }

        [Test]
        public void ScreenPercent_ZeroRadius_ReturnsZero()
        {
            Assert.That(AnimationLodCalculator.ScreenPercent(0d, 10d, 1d), Is.EqualTo(0d));
        }

        [Test]
        public void ScreenPercentOrthographic_UsesOrthoSize()
        {
            Assert.That(AnimationLodCalculator.ScreenPercentOrthographic(2d, 4d), Is.EqualTo(0.5d).Within(1e-9d));
        }

        [Test]
        public void IsVisible_PointInFront_IsVisible()
        {
            AnimationLodCamera camera = AnimationLodCamera.Perspective(AnimationVector.Zero, AnimationVector.Forward, System.Math.PI / 3d, 1.777d);

            Assert.That(AnimationLodCalculator.IsVisible(camera, new AnimationVector(0d, 0d, 10d), 1d), Is.True);
        }

        [Test]
        public void IsVisible_PointBehind_IsCulled()
        {
            AnimationLodCamera camera = AnimationLodCamera.Perspective(AnimationVector.Zero, AnimationVector.Forward, System.Math.PI / 3d, 1.777d);

            Assert.That(AnimationLodCalculator.IsVisible(camera, new AnimationVector(0d, 0d, -10d), 1d), Is.False);
        }

        #endregion

        #region Evaluate

        [Test]
        public void Evaluate_Invisible_ReturnsCulled()
        {
            AnimationLodLevel level = AnimationLodCalculator.Evaluate(0.5d, false, AnimationLodLevel.Full);

            Assert.That(level, Is.EqualTo(AnimationLodLevel.Culled));
        }

        [Test]
        public void Evaluate_LargePercent_UpgradesToFull()
        {
            AnimationLodLevel level = AnimationLodCalculator.Evaluate(0.2d, true, AnimationLodLevel.Culled);

            Assert.That(level, Is.EqualTo(AnimationLodLevel.Full));
        }

        [Test]
        public void Evaluate_Hysteresis_KeepsCurrentLevelNearBoundary()
        {
            // 0.14 已落入 L1 区间，但未越过滞回下界，保持 L0
            AnimationLodLevel level = AnimationLodCalculator.Evaluate(0.14d, true, AnimationLodLevel.Full, 0.2d);

            Assert.That(level, Is.EqualTo(AnimationLodLevel.Full));
        }

        [Test]
        public void Evaluate_Classify_Boundaries()
        {
            Assert.That(AnimationLodCalculator.Classify(0.5d), Is.EqualTo(AnimationLodLevel.Full));
            Assert.That(AnimationLodCalculator.Classify(0.1d), Is.EqualTo(AnimationLodLevel.Reduced));
            Assert.That(AnimationLodCalculator.Classify(0.02d), Is.EqualTo(AnimationLodLevel.Simplified));
            Assert.That(AnimationLodCalculator.Classify(0.001d), Is.EqualTo(AnimationLodLevel.Culled));
        }

        [Test]
        public void UpdatePolicy_MapsLevels()
        {
            Assert.That(AnimationLodCalculator.GetUpdatePolicy(AnimationLodLevel.Full), Is.EqualTo(AnimationUpdatePolicy.EveryFrame));
            Assert.That(AnimationLodCalculator.GetUpdatePolicy(AnimationLodLevel.Reduced), Is.EqualTo(AnimationUpdatePolicy.Throttled));
            Assert.That(AnimationLodCalculator.GetUpdatePolicy(AnimationLodLevel.Simplified), Is.EqualTo(AnimationUpdatePolicy.EventDriven));
            Assert.That(AnimationLodCalculator.GetUpdatePolicy(AnimationLodLevel.Culled), Is.EqualTo(AnimationUpdatePolicy.Paused));
        }

        #endregion

        #region AnimationSkeletonLod

        [Test]
        public void SkeletonLod_Level0_EnablesAllBones()
        {
            AnimationSkeletonLod lod = CreateSkeletonLod();

            Assert.That(lod.CountEnabledBones(AnimationLodLevel.Full), Is.EqualTo(4));
        }

        [Test]
        public void SkeletonLod_Level1_DropsTerminalBones()
        {
            AnimationSkeletonLod lod = CreateSkeletonLod();

            Assert.That(lod.IsBoneEnabled(2, AnimationLodLevel.Reduced), Is.False);
            Assert.That(lod.IsBoneEnabled(1, AnimationLodLevel.Reduced), Is.True);
            Assert.That(lod.CountEnabledBones(AnimationLodLevel.Reduced), Is.EqualTo(3));
        }

        [Test]
        public void SkeletonLod_Level2_KeepsOnlyCoreBones()
        {
            AnimationSkeletonLod lod = CreateSkeletonLod();

            Assert.That(lod.IsBoneEnabled(3, AnimationLodLevel.Simplified), Is.False);
            Assert.That(lod.CountEnabledBones(AnimationLodLevel.Simplified), Is.EqualTo(1));
        }

        [Test]
        public void SkeletonLod_Level3_KeepsRequiredBonesOnly()
        {
            AnimationSkeletonLod lod = CreateSkeletonLod();

            Assert.That(lod.CountEnabledBones(AnimationLodLevel.Culled), Is.EqualTo(1));
            Assert.That(lod.IsBoneEnabled(0, AnimationLodLevel.Culled), Is.True);
            Assert.That(lod.IsBoneEnabled(1, AnimationLodLevel.Culled), Is.False);
        }

        [Test]
        public void SkeletonLod_CollectDisabledBones_FillsOutput()
        {
            AnimationSkeletonLod lod = CreateSkeletonLod();
            var disabled = new System.Collections.Generic.List<int>();

            lod.CollectDisabledBones(AnimationLodLevel.Reduced, disabled);

            Assert.That(disabled.Count, Is.EqualTo(1));
            Assert.That(disabled[0], Is.EqualTo(2));
        }

        private static AnimationSkeletonLod CreateSkeletonLod()
        {
            var tiers = new[]
            {
                AnimationBoneLodTier.Core,
                AnimationBoneLodTier.Secondary,
                AnimationBoneLodTier.Terminal,
                AnimationBoneLodTier.Secondary,
            };

            var required = new[] { true, false, false, false };
            return new AnimationSkeletonLod(tiers, required);
        }

        #endregion

        #region IKSolvers

        [Test]
        public void TwoBone_ReachesTarget_PreservingLengths()
        {
            var root = new AnimationVector(0d, 0d, 0d);
            var mid = new AnimationVector(0d, 1d, 0d);
            var end = new AnimationVector(0d, 2d, 0d);
            var target = new AnimationVector(0.4d, 1.6d, 0d);

            AnimationVector newMid;
            AnimationVector newEnd;
            bool solved = IKSolvers.SolveTwoBone(root, mid, end, target, AnimationVector.Forward, 1d, out newMid, out newEnd);

            Assert.That(solved, Is.True);
            Assert.That(AnimationVector.Distance(root, newMid), Is.EqualTo(1d).Within(1e-3d));
            Assert.That(AnimationVector.Distance(newMid, newEnd), Is.EqualTo(1d).Within(1e-3d));
            Assert.That(AnimationVector.Distance(newEnd, target), Is.LessThan(1e-3d));
        }

        [Test]
        public void TwoBone_WeightZero_KeepsOriginalPose()
        {
            var root = new AnimationVector(0d, 0d, 0d);
            var mid = new AnimationVector(0d, 1d, 0d);
            var end = new AnimationVector(0d, 2d, 0d);

            AnimationVector newMid;
            AnimationVector newEnd;
            IKSolvers.SolveTwoBone(root, mid, end, new AnimationVector(5d, 5d, 5d), AnimationVector.Forward, 0d, out newMid, out newEnd);

            Assert.That(AnimationVector.Distance(mid, newMid), Is.LessThan(1e-9d));
            Assert.That(AnimationVector.Distance(end, newEnd), Is.LessThan(1e-9d));
        }

        [Test]
        public void Fabrik_ConvergesToReachableTarget()
        {
            var positions = new[]
            {
                new AnimationVector(0d, 0d, 0d),
                new AnimationVector(0d, 0d, 1d),
                new AnimationVector(0d, 0d, 2d),
            };

            // 目标偏离链轴，避免共线退化（共线时 FABRIK 会在两解间振荡）。
            var target = new AnimationVector(0.4d, 0.4d, 1.2d);
            bool ok = IKSolvers.SolveFabrik(positions, target, 20, 1e-2d);

            Assert.That(ok, Is.True);
            Assert.That(AnimationVector.Distance(positions[2], target), Is.LessThan(0.05d));
        }

        [Test]
        public void Aim_ClampsToMaxAngle()
        {
            AnimationVector forward = AnimationVector.Forward;
            AnimationVector toTarget = new AnimationVector(1d, 0d, 1d);
            double maxAngle = 0.1d;

            AnimationVector result = IKSolvers.SolveAim(forward, toTarget, maxAngle);

            double dot = AnimationVector.Dot(result.Normalized, forward);
            Assert.That(System.Math.Acos(System.Math.Min(1d, System.Math.Max(-1d, dot))), Is.EqualTo(maxAngle).Within(1e-6d));
        }

        [Test]
        public void Aim_WithinLimit_ReturnsTargetDirection()
        {
            AnimationVector toTarget = new AnimationVector(0.01d, 0d, 1d);

            AnimationVector result = IKSolvers.SolveAim(AnimationVector.Forward, toTarget, 0.5d);

            Assert.That(AnimationVector.Dot(result.Normalized, toTarget.Normalized), Is.EqualTo(1d).Within(1e-6d));
        }

        [Test]
        public void FootPelvis_ReturnsLowestDelta_Clamped()
        {
            Assert.That(IKSolvers.SolveFootPelvisOffset(-0.1d, -0.25d, 1d), Is.EqualTo(-0.25d).Within(1e-9d));
            Assert.That(IKSolvers.SolveFootPelvisOffset(-0.1d, -0.9d, 0.2d), Is.EqualTo(-0.2d).Within(1e-9d));
        }

        [Test]
        public void BodyIK_MovesAffectedBoneTowardsTarget()
        {
            var positions = new[]
            {
                new AnimationVector(0d, 0d, 0d),
                new AnimationVector(0d, 1d, 0d),
            };

            var target = new AnimationVector(0d, 2d, 0d);
            double before = AnimationVector.Distance(positions[1], target);

            IKSolvers.SolveBodyIK(positions, 1, target, 0.5d, 12);

            Assert.That(AnimationVector.Distance(positions[1], target), Is.LessThan(before));
        }

        #endregion
    }
}
