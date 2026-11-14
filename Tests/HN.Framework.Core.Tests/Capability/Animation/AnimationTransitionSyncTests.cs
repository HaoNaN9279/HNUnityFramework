using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Sync;
using HN.Framework.Core.Level.Logic.Animation.Transition;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// 过渡（惯性化曲线/过渡状态）与同步相位匹配的单元测试。
    /// </summary>
    [TestFixture]
    public class AnimationTransitionSyncTests
    {
        #region InertializationCurve

        [Test]
        public void Curve_Omega_IsTwoPiOverPeriod()
        {
            Assert.That(InertializationCurve.Omega(0.5d), Is.EqualTo(System.Math.PI * 4d).Within(1e-9d));
        }

        [Test]
        public void Curve_ZeroPeriod_ReturnsZero()
        {
            Assert.That(InertializationCurve.Omega(0d), Is.EqualTo(0d));
            Assert.That(InertializationCurve.Evaluate(1d, 1d, 0d, 0.1d), Is.EqualTo(0d));
        }

        [Test]
        public void Curve_AtStart_EqualsInitialOffset()
        {
            Assert.That(InertializationCurve.Evaluate(2d, 0d, 0.3d, 0d), Is.EqualTo(2d).Within(1e-9d));
        }

        [Test]
        public void Curve_InitialVelocity_MatchesDerivative()
        {
            // t=0 处导数应等于 v0
            Assert.That(InertializationCurve.EvaluateVelocity(1d, 3d, 0.3d, 0d), Is.EqualTo(3d).Within(1e-9d));
        }

        [Test]
        public void Curve_DecaysTowardsZero()
        {
            double almostEnd = InertializationCurve.Evaluate(1d, 0d, 0.2d, 0.2d);

            Assert.That(System.Math.Abs(almostEnd), Is.LessThan(0.2d));
        }

        [Test]
        public void Curve_ResolvePeriod_IsClamped()
        {
            Assert.That(InertializationCurve.ResolvePeriod(0.1d, 100d, 0.05d, 0.5d, 0.5d), Is.EqualTo(0.5d).Within(1e-9d));
            Assert.That(InertializationCurve.ResolvePeriod(0.01d, 0d, 0.05d, 0.5d, 0.5d), Is.EqualTo(0.05d).Within(1e-9d));
        }

        [Test]
        public void Curve_SmoothStep_ClampsOutsideRange()
        {
            Assert.That(InertializationCurve.SmoothStep(-1d), Is.EqualTo(0d));
            Assert.That(InertializationCurve.SmoothStep(2d), Is.EqualTo(1d));
            Assert.That(InertializationCurve.SmoothStep(0.5d), Is.EqualTo(0.5d).Within(1e-9d));
        }

        #endregion

        #region AnimationTransitionState

        [Test]
        public void Transition_BeginWithZeroDuration_IsInactive()
        {
            var transition = new AnimationTransitionState();
            transition.Begin(AnimationTransitionPolicy.CrossFade, 0d, 1, 2);

            Assert.That(transition.IsActive, Is.False);
            Assert.That(transition.Progress, Is.EqualTo(1d).Within(1e-9d));
        }

        [Test]
        public void Transition_CrossFade_BlendsWeights()
        {
            var transition = new AnimationTransitionState();
            transition.Begin(AnimationTransitionPolicy.CrossFade, 0.2d, 1, 2);

            Assert.That(transition.IsActive, Is.True);
            Assert.That(transition.Progress, Is.EqualTo(0d).Within(1e-9d));

            transition.Tick(0.1d);

            Assert.That(transition.Progress, Is.EqualTo(0.5d).Within(1e-9d));
            Assert.That(transition.SourceWeight, Is.EqualTo(0.5d).Within(1e-9d));
            Assert.That(transition.TargetWeight, Is.EqualTo(0.5d).Within(1e-9d));
        }

        [Test]
        public void Transition_CompletesAfterDuration()
        {
            var transition = new AnimationTransitionState();
            transition.Begin(AnimationTransitionPolicy.CrossFade, 0.1d, 1, 2);

            transition.Tick(0.2d);

            Assert.That(transition.IsActive, Is.False);
            Assert.That(transition.Progress, Is.EqualTo(1d).Within(1e-9d));
            Assert.That(transition.TargetWeight, Is.EqualTo(1d).Within(1e-9d));
        }

        [Test]
        public void Transition_Inertialization_UsesCurve()
        {
            var transition = new AnimationTransitionState();
            transition.Begin(AnimationTransitionPolicy.Inertialization, 0.3d, 1, 2);

            double atStart = transition.EvaluateInertializedOffset(1d, 0d);
            transition.Tick(0.15d);
            double middle = transition.EvaluateInertializedOffset(1d, 0d);

            Assert.That(atStart, Is.EqualTo(1d).Within(1e-9d));
            Assert.That(System.Math.Abs(middle), Is.LessThan(System.Math.Abs(atStart)));
        }

        [Test]
        public void Transition_NonInertialization_EvaluatesToZero()
        {
            var transition = new AnimationTransitionState();
            transition.Begin(AnimationTransitionPolicy.CrossFade, 0.2d, 1, 2);

            Assert.That(transition.EvaluateInertializedOffset(1d, 0d), Is.EqualTo(0d));
        }

        [Test]
        public void Transition_Cancel_Deactivates()
        {
            var transition = new AnimationTransitionState();
            transition.Begin(AnimationTransitionPolicy.CrossFade, 0.2d, 1, 2);
            transition.Cancel();

            Assert.That(transition.IsActive, Is.False);
        }

        [Test]
        public void Transition_BeginAdaptive_ClampsDuration()
        {
            var transition = new AnimationTransitionState();
            transition.BeginAdaptive(0.1d, 100d, 0.05d, 0.4d, 0.5d, 1, 2);

            Assert.That(transition.Duration, Is.EqualTo(0.4d).Within(1e-9d));
        }

        #endregion

        #region AnimationSyncMatcher

        [Test]
        public void Sync_Advance_WrapsWhenLooping()
        {
            double phase = AnimationSyncMatcher.Advance(0.9d, 0.2d, 1d, 1d, true);

            Assert.That(phase, Is.EqualTo(0.1d).Within(1e-9d));
        }

        [Test]
        public void Sync_Advance_ClampsWhenNotLooping()
        {
            double phase = AnimationSyncMatcher.Advance(0.9d, 0.2d, 1d, 1d, false);

            Assert.That(phase, Is.EqualTo(1d).Within(1e-9d));
        }

        [Test]
        public void Sync_Direct_PreservesPhase()
        {
            AnimationSyncClipEntry source = CreateClip(1, 1d, 0.25d, 0.75d);
            AnimationSyncClipEntry target = CreateClip(2, 1d, 0.1d, 0.6d);

            double phase = AnimationSyncMatcher.MatchPhase(0.4d, source, target, AnimationSyncSemantic.FootPlantLeft, AnimationSyncMatchMode.Direct, 0d);

            Assert.That(phase, Is.EqualTo(0.4d).Within(1e-9d));
        }

        [Test]
        public void Sync_Predictive_MapsByMarkerInterval()
        {
            AnimationSyncClipEntry source = CreateClip(1, 1d, 0.25d, 0.75d);
            AnimationSyncClipEntry target = CreateClip(2, 1d, 0.1d, 0.6d);

            double phase = AnimationSyncMatcher.MatchPhase(0.4d, source, target, AnimationSyncSemantic.FootPlantLeft, AnimationSyncMatchMode.Predictive, 0d);

            // 源区间比例 (0.4-0.25)/0.5 = 0.3，映射到目标区间 [0.1,0.6] → 0.25
            Assert.That(phase, Is.EqualTo(0.25d).Within(1e-6d));
        }

        [Test]
        public void Sync_TryMapByMarkers_ReportsSuccess()
        {
            AnimationSyncClipEntry source = CreateClip(1, 1d, 0.2d, 0.6d);
            AnimationSyncClipEntry target = CreateClip(2, 1d, 0f, 0.8d);

            double mapped;
            bool ok = AnimationSyncMatcher.TryMapByMarkers(0.4d, source, target, AnimationSyncSemantic.FootPlantLeft, out mapped);

            Assert.That(ok, Is.True);
            Assert.That(mapped, Is.EqualTo(0.4d).Within(1e-6d));
        }

        private static AnimationSyncClipEntry CreateClip(int stateHash, double duration, double firstMarker, double secondMarker)
        {
            var clip = new AnimationSyncClipEntry
            {
                StateHash = stateHash,
                Duration = duration,
                Loop = true,
            };

            clip.AddMarker(firstMarker, AnimationSyncSemantic.FootPlantLeft);
            clip.AddMarker(secondMarker, AnimationSyncSemantic.FootPlantLeft);
            return clip;
        }

        #endregion
    }
}
