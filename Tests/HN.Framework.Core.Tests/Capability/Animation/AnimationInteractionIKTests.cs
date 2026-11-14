using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Rig;
using NUnit.Framework;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// 交互 IK 导演测试（文档 20）。
    /// </summary>
    [TestFixture]
    public class AnimationInteractionIKTests
    {
        private sealed class FixedProvider : IIKGoalProvider
        {
            public AnimationVector Position;
            public double Weight = 1d;

            public bool TryGetGoal(int goalHash, out AnimationVector worldPosition, out double weight)
            {
                worldPosition = Position;
                weight = Weight;
                return true;
            }
        }

        private static InteractionIKRequest Request(double blendIn, double hold, double blendOut)
        {
            return InteractionIKRequest.Create(0x1234, new AnimationVector(1d, 2d, 3d), blendIn, hold, blendOut);
        }

        [Test]
        public void Play_StartsInactiveWeightAtZero()
        {
            var director = new InteractionIKDirector();
            director.Play(Request(0.2d, 0.5d, 0.2d));

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.Weight, Is.EqualTo(0d));
            Assert.That(director.GoalHash, Is.EqualTo(0x1234));
        }

        [Test]
        public void Play_ZeroBlendIn_StartsAtFullWeight()
        {
            var director = new InteractionIKDirector();
            director.Play(Request(0d, 0.5d, 0.2d));

            Assert.That(director.Weight, Is.EqualTo(1d));
        }

        [Test]
        public void Tick_RampsUpDuringBlendIn()
        {
            var director = new InteractionIKDirector();
            director.Play(Request(0.2d, 0.5d, 0.2d));

            director.Tick(0.1d);

            Assert.That(director.Weight, Is.GreaterThan(0.4d));
            Assert.That(director.Weight, Is.LessThan(1d));
        }

        [Test]
        public void Tick_HoldsAtOne()
        {
            var director = new InteractionIKDirector();
            director.Play(Request(0.1d, 1d, 0.1d));

            director.Tick(0.1d);
            director.Tick(0.5d);

            Assert.That(director.Weight, Is.EqualTo(1d));
        }

        [Test]
        public void Tick_FadesOutAndDeactivates()
        {
            var director = new InteractionIKDirector();
            director.Play(Request(0.1d, 0.1d, 0.2d));

            director.Tick(0.1d);
            director.Tick(0.1d);
            director.Tick(0.1d);
            Assert.That(director.Weight, Is.GreaterThan(0d));
            Assert.That(director.Weight, Is.LessThan(1d));

            director.Tick(0.2d);
            Assert.That(director.IsActive, Is.False);
            Assert.That(director.Weight, Is.EqualTo(0d));
        }

        [Test]
        public void TryGetGoal_ReturnsTargetWhileActive()
        {
            var director = new InteractionIKDirector();
            director.Play(Request(0d, 1d, 0d));

            Assert.That(director.TryGetGoal(0x1234, out AnimationVector position, out double weight), Is.True);
            Assert.That(position.X, Is.EqualTo(1d));
            Assert.That(position.Y, Is.EqualTo(2d));
            Assert.That(position.Z, Is.EqualTo(3d));
            Assert.That(weight, Is.EqualTo(1d));
        }

        [Test]
        public void TryGetGoal_UnknownGoalFallsBack()
        {
            var director = new InteractionIKDirector();
            var fallback = new FixedProvider { Position = new AnimationVector(9d, 9d, 9d), Weight = 0.5d };
            director.BindBaseProvider(fallback);
            director.Play(Request(0d, 1d, 0d));

            Assert.That(director.TryGetGoal(0x9999, out AnimationVector position, out double weight), Is.True);
            Assert.That(position.X, Is.EqualTo(9d));
            Assert.That(weight, Is.EqualTo(0.5d));
        }

        [Test]
        public void TryGetGoal_WithoutFallback_ReturnsFalse()
        {
            var director = new InteractionIKDirector();

            Assert.That(director.TryGetGoal(0x1234, out _, out double weight), Is.False);
            Assert.That(weight, Is.EqualTo(0d));
        }

        [Test]
        public void Cancel_ClearsState()
        {
            var director = new InteractionIKDirector();
            director.Play(Request(0d, 1d, 0d));

            director.Cancel();

            Assert.That(director.IsActive, Is.False);
            Assert.That(director.Weight, Is.EqualTo(0d));
            Assert.That(director.GoalHash, Is.EqualTo(0));
        }

        [Test]
        public void Play_RepointGoal_ResetsTimer()
        {
            var director = new InteractionIKDirector();
            director.Play(Request(0.2d, 1d, 0d));
            director.Tick(0.2d);
            Assert.That(director.Weight, Is.EqualTo(1d));

            director.Play(InteractionIKRequest.Create(0x777, new AnimationVector(4d, 5d, 6d), 0.2d, 0d, 0d));

            Assert.That(director.GoalHash, Is.EqualTo(0x777));
            Assert.That(director.Elapsed, Is.EqualTo(0d));
            Assert.That(director.Weight, Is.EqualTo(0d));
        }
    }
}
