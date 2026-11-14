using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Procedural;
using NUnit.Framework;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// 原地转向控制器测试（文档 23）。
    /// </summary>
    [TestFixture]
    public class TurnInPlaceTests
    {
        private static TurnInPlaceConfig Config()
        {
            return new TurnInPlaceConfig
            {
                TurnLeft90 = AnimationHash.Compute("turn_left_90"),
                TurnRight90 = AnimationHash.Compute("turn_right_90"),
                TurnLeft180 = AnimationHash.Compute("turn_left_180"),
                TurnRight180 = AnimationHash.Compute("turn_right_180"),
            };
        }

        [Test]
        public void BelowThreshold_DoesNotTurn()
        {
            var controller = new TurnInPlaceController(Config());

            Assert.That(controller.Evaluate(20d), Is.False);
            Assert.That(controller.IsTurning, Is.False);
            Assert.That(controller.RequestedAnimation, Is.EqualTo(0));
        }

        [Test]
        public void RightTurn_PicksRightClip()
        {
            var controller = new TurnInPlaceController(Config());

            Assert.That(controller.Evaluate(-60d), Is.True);
            Assert.That(controller.RequestedAnimation, Is.EqualTo(AnimationHash.Compute("turn_right_90")));
        }

        [Test]
        public void LeftTurn_PicksLeftClip()
        {
            var controller = new TurnInPlaceController(Config());

            Assert.That(controller.Evaluate(60d), Is.True);
            Assert.That(controller.RequestedAnimation, Is.EqualTo(AnimationHash.Compute("turn_left_90")));
        }

        [Test]
        public void LargeTurn_Uses180Clip()
        {
            var controller = new TurnInPlaceController(Config());

            Assert.That(controller.Evaluate(200d), Is.True);
            Assert.That(controller.RequestedAnimation, Is.EqualTo(AnimationHash.Compute("turn_left_180")));
        }

        [Test]
        public void PlayRate_ScalesWithAngleAndClamps()
        {
            var controller = new TurnInPlaceController(Config());

            controller.Evaluate(45d);
            Assert.That(controller.PlayRate, Is.EqualTo(0.6d).Within(1e-9));

            controller.Evaluate(90d);
            Assert.That(controller.PlayRate, Is.EqualTo(1d).Within(1e-9));

            controller.Evaluate(130d);
            Assert.That(controller.PlayRate, Is.EqualTo(1.444444444d).Within(1e-6));
        }

        [Test]
        public void MissingLargeClip_FallsBackTo90()
        {
            TurnInPlaceConfig config = Config();
            config.TurnLeft180 = 0;
            var controller = new TurnInPlaceController(config);

            Assert.That(controller.Evaluate(200d), Is.True);
            Assert.That(controller.RequestedAnimation, Is.EqualTo(AnimationHash.Compute("turn_left_90")));
        }

        [Test]
        public void MissingClips_ReturnsFalse()
        {
            var controller = new TurnInPlaceController(new TurnInPlaceConfig());

            Assert.That(controller.Evaluate(90d), Is.False);
            Assert.That(controller.IsTurning, Is.False);
        }

        [Test]
        public void Complete_ResetsState()
        {
            var controller = new TurnInPlaceController(Config());
            controller.Evaluate(90d);

            controller.Complete();

            Assert.That(controller.IsTurning, Is.False);
            Assert.That(controller.RequestedAnimation, Is.EqualTo(0));
            Assert.That(controller.PlayRate, Is.EqualTo(1d));
        }
    }
}
