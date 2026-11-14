using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Secondary;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// XPBD 布料与二次运动求解器测试。
    /// </summary>
    [TestFixture]
    public class AnimationSecondaryTests
    {
        private static ClothMesh CreateVerticalStrip(int particleCount, double spacing, out double restLength)
        {
            var particles = new AnimationVector[particleCount];
            var inverseMasses = new double[particleCount];
            for (int i = 0; i < particleCount; i++)
            {
                particles[i] = new AnimationVector(0d, -spacing * i, 0d);
                inverseMasses[i] = i == 0 ? 0d : 1d;
            }

            var cloth = new ClothMesh();
            cloth.Reset(particles, inverseMasses);
            for (int i = 0; i < particleCount - 1; i++)
            {
                cloth.AddConstraint(i, i + 1);
            }

            restLength = spacing;
            return cloth;
        }

        [Test]
        public void Cloth_KeepsRestLengthUnderGravity()
        {
            ClothMesh cloth = CreateVerticalStrip(3, 0.5d, out double restLength);
            cloth.Gravity = new AnimationVector(0d, -9.81d, 0d);
            cloth.Iterations = 8;

            for (int i = 0; i < 20; i++)
            {
                cloth.Step(1d / 60d);
            }

            double distance = (cloth.Particles[1] - cloth.Particles[0]).Magnitude;
            Assert.That(distance, Is.EqualTo(restLength).Within(0.02d));
        }

        [Test]
        public void Cloth_FixedParticle_DoesNotMove()
        {
            ClothMesh cloth = CreateVerticalStrip(2, 0.5d, out _);

            for (int i = 0; i < 10; i++)
            {
                cloth.Step(1d / 60d);
            }

            Assert.That(cloth.Particles[0].Y, Is.EqualTo(0d).Within(1e-9d));
        }

        [Test]
        public void Cloth_GroundCollider_StopsPenetration()
        {
            var cloth = new ClothMesh();
            var particles = new[]
            {
                new AnimationVector(0d, 0.5d, 0d),
                new AnimationVector(0d, 0.4d, 0d),
            };
            cloth.Reset(particles, new[] { 0d, 1d });
            cloth.AddConstraint(0, 1);
            cloth.Gravity = new AnimationVector(0d, -9.81d, 0d);
            var colliders = new IDynamicBoneCollider[] { new GroundBoneCollider { Height = 0d } };

            for (int i = 0; i < 40; i++)
            {
                cloth.Step(1d / 60d, colliders, 0.05d);
            }

            Assert.That(cloth.Particles[1].Y, Is.GreaterThan(0.04d));
        }

        [Test]
        public void Cloth_Compliance_AllowsStretch()
        {
            ClothMesh rigid = CreateVerticalStrip(2, 0.5d, out _);
            ClothMesh soft = CreateVerticalStrip(2, 0.5d, out _);
            soft.ClearConstraints();
            soft.AddConstraint(0, 1, 0.05d);

            for (int i = 0; i < 30; i++)
            {
                rigid.Step(1d / 60d);
                soft.Step(1d / 60d);
            }

            double rigidLength = (rigid.Particles[1] - rigid.Particles[0]).Magnitude;
            double softLength = (soft.Particles[1] - soft.Particles[0]).Magnitude;

            Assert.That(softLength, Is.GreaterThan(rigidLength));
        }

        [Test]
        public void Cloth_Damping_SlowsFreeFall()
        {
            ClothMesh damped = CreateFreeFallCloth();
            ClothMesh free = CreateFreeFallCloth();
            damped.Damping = 0.5d;

            for (int i = 0; i < 20; i++)
            {
                damped.Step(1d / 60d);
                free.Step(1d / 60d);
            }

            double dampedFall = -damped.Particles[1].Y;
            double freeFall = -free.Particles[1].Y;

            Assert.That(dampedFall, Is.GreaterThan(0d));
            Assert.That(dampedFall, Is.LessThan(freeFall));
        }

        private static ClothMesh CreateFreeFallCloth()
        {
            var cloth = new ClothMesh();
            cloth.Reset(
                new[] { AnimationVector.Zero, new AnimationVector(0d, -0.5d, 0d) },
                new[] { 0d, 1d });
            return cloth;
        }

        [Test]
        public void Cloth_ComputeCenter_ReturnsAverage()
        {
            var cloth = new ClothMesh();
            cloth.Reset(new[] { new AnimationVector(0d, 0d, 0d), new AnimationVector(2d, 0d, 0d) });

            AnimationVector center = cloth.ComputeCenter();

            Assert.That(center.X, Is.EqualTo(1d).Within(1e-9d));
        }
    }
}
