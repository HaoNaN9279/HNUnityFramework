using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Montage;
using HN.Framework.Core.Level.Logic.Animation.Warping;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// Montage 播放器与运动扭曲的单元测试。
    /// </summary>
    [TestFixture]
    public class AnimationMontageWarpTests
    {
        #region AnimationMontagePlayer

        [Test]
        public void Montage_Play_SetsPlayingState()
        {
            var player = new AnimationMontagePlayer();
            AnimationMontageDef def = CreateMontage(2d, false);

            player.Play(def);

            Assert.That(player.IsPlaying, Is.True);
            Assert.That(player.IsFinished, Is.False);
            Assert.That(player.NormalizedTime, Is.EqualTo(0d).Within(1e-9d));
        }

        [Test]
        public void Montage_Tick_AdvancesNormalizedTime()
        {
            var player = new AnimationMontagePlayer();
            player.Play(CreateMontage(2d, false));

            player.Tick(0.5d, null);

            Assert.That(player.NormalizedTime, Is.EqualTo(0.25d).Within(1e-9d));
            Assert.That(player.Time, Is.EqualTo(0.5d).Within(1e-9d));
        }

        [Test]
        public void Montage_Tick_FiresNotifyWhenCrossed()
        {
            var player = new AnimationMontagePlayer();
            AnimationMontageDef def = CreateMontage(2d, false);
            def.AddNotify(0.5d, 111, "hit");
            player.Play(def);

            var events = new System.Collections.Generic.List<AnimationFrameEvent>();
            player.Tick(1.1d, events);

            Assert.That(events.Count, Is.EqualTo(1));
            Assert.That(events[0].EventHash, Is.EqualTo(111));
        }

        [Test]
        public void Montage_Tick_DoesNotRefireNotifyBeforeCrossing()
        {
            var player = new AnimationMontagePlayer();
            AnimationMontageDef def = CreateMontage(2d, false);
            def.AddNotify(0.5d, 111, "hit");
            player.Play(def);

            var events = new System.Collections.Generic.List<AnimationFrameEvent>();
            player.Tick(0.4d, events);

            Assert.That(events.Count, Is.EqualTo(0));
        }

        [Test]
        public void Montage_NonLoop_FinishesAtEnd()
        {
            var player = new AnimationMontagePlayer();
            player.Play(CreateMontage(1d, false));

            player.Tick(1.5d, null);

            Assert.That(player.IsFinished, Is.True);
            Assert.That(player.IsPlaying, Is.False);
            Assert.That(player.NormalizedTime, Is.EqualTo(1d).Within(1e-9d));
        }

        [Test]
        public void Montage_Loop_WrapsNormalizedTime()
        {
            var player = new AnimationMontagePlayer();
            player.Play(CreateMontage(1d, true));

            player.Tick(1.25d, null);

            Assert.That(player.NormalizedTime, Is.EqualTo(0.25d).Within(1e-9d));
            Assert.That(player.IsPlaying, Is.True);
        }

        [Test]
        public void Montage_Section_AdvancesToNextSection()
        {
            var player = new AnimationMontagePlayer();
            AnimationMontageDef def = CreateMontage(1d, false);
            def.AddSection("intro", 0d, 0.5d, "loop");
            def.AddSection("loop", 0.5d, 1d, null);
            player.Play(def);

            player.Tick(0.55d, null);

            Assert.That(player.SectionName, Is.EqualTo("loop"));
        }

        [Test]
        public void Montage_PlayWithSection_StartsAtSectionBoundary()
        {
            var player = new AnimationMontagePlayer();
            AnimationMontageDef def = CreateMontage(1d, false);
            def.AddSection("intro", 0d, 0.5d, "loop");
            def.AddSection("loop", 0.5d, 1d, null);

            player.Play(def, "loop");

            Assert.That(player.NormalizedTime, Is.EqualTo(0.5d).Within(1e-9d));
            Assert.That(player.SectionIndex, Is.EqualTo(1));
        }

        [Test]
        public void Montage_InterruptRule_RespectsPriorityAndWindow()
        {
            var player = new AnimationMontagePlayer();
            AnimationMontageDef def = CreateMontage(1d, false);
            def.InterruptRule = new MontageInterruptRule
            {
                MinNormalizedTime = 0.2d,
                MaxNormalizedTime = 0.9d,
                MinInterruptPriority = 3,
            };

            player.Play(def);

            // 尚未进入可打断窗口
            Assert.That(player.CanBeInterrupted(5, false), Is.False);

            player.Tick(0.5d, null);

            // 窗口内且优先级足够
            Assert.That(player.CanBeInterrupted(5, false), Is.True);
            // 优先级不足
            Assert.That(player.CanBeInterrupted(1, false), Is.False);
        }

        [Test]
        public void Montage_JumpToSection_ResetsPhase()
        {
            var player = new AnimationMontagePlayer();
            AnimationMontageDef def = CreateMontage(1d, false);
            def.AddSection("intro", 0d, 0.5d, "loop");
            def.AddSection("loop", 0.5d, 1d, null);
            player.Play(def);
            player.Tick(0.6d, null);

            Assert.That(player.JumpToSection("intro"), Is.True);
            Assert.That(player.NormalizedTime, Is.EqualTo(0d).Within(1e-9d));
        }

        private static AnimationMontageDef CreateMontage(double duration, bool loop)
        {
            return new AnimationMontageDef
            {
                Hash = AnimationHash.Compute("test_montage"),
                Name = "test_montage",
                Duration = duration,
                Loop = loop,
                BlendInTime = 0d,
                BlendOutTime = 0d,
            };
        }

        #endregion

        #region Motion Warping

        [Test]
        public void Warping_Begin_ComputesCompensation()
        {
            var warping = new AnimationMotionWarping();
            MotionWarpingDef def = CreateWarpDef(AnimationWarpType.Combined);

            warping.Begin(
                def,
                AnimationWarpTarget.Create(AnimationVector.Zero, 0d),
                AnimationWarpTarget.Create(new AnimationVector(2d, 0d, 0d), 0d),
                new AnimationVector(0.5d, 0d, 0d),
                0d);

            Assert.That(warping.IsActive, Is.True);
            Assert.That(warping.Compensation.X, Is.EqualTo(1.5d).Within(1e-9d));
        }

        [Test]
        public void Warping_TotalCompensationAppliedExactly()
        {
            var warping = new AnimationMotionWarping();
            MotionWarpingDef def = CreateWarpDef(AnimationWarpType.Translation);

            warping.Begin(
                def,
                AnimationWarpTarget.Create(AnimationVector.Zero, 0d),
                AnimationWarpTarget.Create(new AnimationVector(2d, 0d, 0d), 0d),
                AnimationVector.Zero,
                0d);

            AnimationWarpResult first = warping.Evaluate(0.5d, AnimationVector.Zero, 0d);
            AnimationWarpResult second = warping.Evaluate(1d, AnimationVector.Zero, 0d);

            Assert.That(first.Delta.X, Is.EqualTo(1d).Within(1e-9d));
            Assert.That(second.Delta.X, Is.EqualTo(1d).Within(1e-9d));
            Assert.That(first.Delta.X + second.Delta.X, Is.EqualTo(warping.Compensation.X).Within(1e-9d));
        }

        [Test]
        public void Warping_TranslationOnly_DoesNotAffectFacing()
        {
            var warping = new AnimationMotionWarping();
            MotionWarpingDef def = CreateWarpDef(AnimationWarpType.Translation);

            warping.Begin(
                def,
                AnimationWarpTarget.Create(AnimationVector.Zero, 0d),
                AnimationWarpTarget.Create(AnimationVector.Zero, 1d),
                AnimationVector.Zero,
                0d);

            AnimationWarpResult result = warping.Evaluate(1d, AnimationVector.Zero, 0d);

            Assert.That(result.FacingDelta, Is.EqualTo(0d).Within(1e-9d));
        }

        [Test]
        public void Warping_RotationOnly_DoesNotAffectPosition()
        {
            var warping = new AnimationMotionWarping();
            MotionWarpingDef def = CreateWarpDef(AnimationWarpType.Rotation);

            warping.Begin(
                def,
                AnimationWarpTarget.Create(AnimationVector.Zero, 0d),
                AnimationWarpTarget.Create(new AnimationVector(5d, 0d, 0d), 1d),
                AnimationVector.Zero,
                0d);

            AnimationWarpResult result = warping.Evaluate(1d, AnimationVector.Zero, 0d);

            Assert.That(result.Delta.X, Is.EqualTo(0d).Within(1e-9d));
            Assert.That(result.FacingDelta, Is.EqualTo(1d).Within(1e-9d));
        }

        [Test]
        public void Warping_EvaluateAlpha_Smoothstep()
        {
            var window = new AnimationWarpWindow
            {
                StartNormalizedTime = 0.2d,
                EndNormalizedTime = 0.6d,
                Type = AnimationWarpType.Combined,
            };

            Assert.That(AnimationMotionWarping.EvaluateAlpha(window, 0.1d), Is.EqualTo(0d));
            Assert.That(AnimationMotionWarping.EvaluateAlpha(window, 0.4d), Is.EqualTo(0.5d).Within(1e-9d));
            Assert.That(AnimationMotionWarping.EvaluateAlpha(window, 0.9d), Is.EqualTo(1d));
        }

        [Test]
        public void Warping_End_Deactivates()
        {
            var warping = new AnimationMotionWarping();
            warping.Begin(CreateWarpDef(AnimationWarpType.Translation), AnimationWarpTarget.Create(AnimationVector.Zero, 0d), AnimationWarpTarget.Create(AnimationVector.One, 0d), AnimationVector.Zero, 0d);
            warping.End();

            Assert.That(warping.IsActive, Is.False);
        }

        private static MotionWarpingDef CreateWarpDef(AnimationWarpType type)
        {
            var def = new MotionWarpingDef
            {
                Hash = AnimationHash.Compute("warp"),
                Name = "warp",
            };

            def.AddWindow(0d, 1d, type);
            return def;
        }

        #endregion
    }
}
