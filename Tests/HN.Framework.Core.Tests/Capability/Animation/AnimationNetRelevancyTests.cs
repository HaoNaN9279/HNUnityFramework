using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Net;
using HN.Framework.Core.Level.Logic.Animation.Secondary;
using NUnit.Framework;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// 网络相关性过滤与布料弯曲约束测试（文档 19 / 22）。
    /// </summary>
    [TestFixture]
    public class AnimationNetRelevancyTests
    {
        private static AnimationStateSnapshot Snapshot(AnimationLodLevel lod)
        {
            var snapshot = new AnimationStateSnapshot
            {
                DominantStateHash = AnimationHash.Compute("run"),
                NormalizedTime = 0.25d,
                Speed = 1d,
                LodLevel = lod,
            };
            return snapshot;
        }

        [Test]
        public void Sender_SendsAtFullDetail()
        {
            var sender = new AnimationStateSender();

            Assert.That(sender.ShouldSend(Snapshot(AnimationLodLevel.Full), 0.01d, out _), Is.True);
        }

        [Test]
        public void Sender_SkipsCulledInstance()
        {
            var sender = new AnimationStateSender();

            Assert.That(sender.ShouldSend(Snapshot(AnimationLodLevel.Culled), 0.2d, out _), Is.False);
        }

        [Test]
        public void Sender_ResumesAfterBecomingRelevant()
        {
            var sender = new AnimationStateSender();
            sender.ShouldSend(Snapshot(AnimationLodLevel.Full), 0.01d, out _);
            Assert.That(sender.ShouldSend(Snapshot(AnimationLodLevel.Culled), 0.2d, out _), Is.False);

            Assert.That(sender.ShouldSend(Snapshot(AnimationLodLevel.Full), 0.001d, out AnimationNetState state),
                Is.True);
            Assert.That(state.StateHash, Is.EqualTo((ushort)(AnimationHash.Compute("run") & 0xFFFF)));
        }

        [Test]
        public void Sender_LowerMaxLodFiltersSimplified()
        {
            var sender = new AnimationStateSender { MaxLodLevel = AnimationLodLevel.Reduced };

            Assert.That(sender.ShouldSend(Snapshot(AnimationLodLevel.Simplified), 0.2d, out _), Is.False);
            Assert.That(sender.ShouldSend(Snapshot(AnimationLodLevel.Reduced), 0.01d, out _), Is.True);
        }
    }

    /// <summary>
    /// 布料弯曲约束测试。
    /// </summary>
    [TestFixture]
    public class AnimationClothBendingTests
    {
        private static ClothMesh CreateLine(int count)
        {
            var cloth = new ClothMesh();
            var particles = new AnimationVector[count];
            for (int i = 0; i < count; i++)
            {
                particles[i] = new AnimationVector(i * 0.1d, 0d, 0d);
            }

            cloth.Reset(particles);
            return cloth;
        }

        [Test]
        public void AddBendingConstraints_AddsStrideLinks()
        {
            ClothMesh cloth = CreateLine(6);

            int added = cloth.AddBendingConstraints(2);

            Assert.That(added, Is.EqualTo(4));
            Assert.That(cloth.ConstraintCount, Is.EqualTo(4));
        }

        [Test]
        public void AddBendingConstraints_InvalidStride_AddsNothing()
        {
            ClothMesh cloth = CreateLine(4);

            Assert.That(cloth.AddBendingConstraints(0), Is.EqualTo(0));
            Assert.That(cloth.ConstraintCount, Is.EqualTo(0));
        }

        [Test]
        public void BendingConstraints_KeepChainStraight()
        {
            ClothMesh cloth = CreateLine(4);
            cloth.AddConstraint(0, 1);
            cloth.AddConstraint(1, 2);
            cloth.AddConstraint(2, 3);
            cloth.AddBendingConstraints(2);
            cloth.InverseMasses[0] = 0d;
            cloth.InverseMasses[3] = 0d;
            cloth.Gravity = AnimationVector.Zero;

            // 中段粒子被推离轴线后，弯曲约束应把它拉回
            cloth.Particles[1] = cloth.Particles[1] + new AnimationVector(0d, 0.3d, 0d);
            for (int i = 0; i < 30; i++)
            {
                cloth.Step(1d / 60d);
            }

            Assert.That(cloth.Particles[1].Y, Is.LessThan(0.15d));
        }
    }
}
