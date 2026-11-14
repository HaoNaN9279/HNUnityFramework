using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.Rig;
using NUnit.Framework;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// IK Retargeter 测试（文档 17：Chain Map + 对位姿态 + 运行时重定向）。
    /// </summary>
    [TestFixture]
    public class AnimationRetargeterTests
    {
        #region 旋转传递

        [Test]
        public void Transfer_IdenticalPose_KeepsTargetReference()
        {
            var sourcePose = new RetargetPose();
            var targetPose = new RetargetPose();
            var target = new AnimationQuaternion[2];

            bool ok = AnimationRetargeter.TransferChainRotations(
                new[] { AnimationQuaternion.Identity, AnimationQuaternion.Identity },
                sourcePose, targetPose, target);

            Assert.That(ok, Is.True);
            Assert.That(target[0].W, Is.EqualTo(1d).Within(1e-9));
            Assert.That(target[1].W, Is.EqualTo(1d).Within(1e-9));
        }

        [Test]
        public void Transfer_NinetyDegrees_ProducesSameRotationOnTarget()
        {
            var sourcePose = new RetargetPose();
            var targetPose = new RetargetPose();
            var target = new AnimationQuaternion[1];
            AnimationQuaternion quarter = AnimationQuaternion.AngleAxis(System.Math.PI / 2d, AnimationVector.Up);

            AnimationRetargeter.TransferChainRotations(new[] { quarter }, sourcePose, targetPose, target);

            AnimationVector rotated = AnimationQuaternion.Rotate(target[0], AnimationVector.Forward);
            Assert.That(rotated.X, Is.EqualTo(1d).Within(1e-6));
            Assert.That(rotated.Z, Is.EqualTo(0d).Within(1e-6));
        }

        [Test]
        public void Transfer_ComposesWithTargetReference()
        {
            var sourcePose = new RetargetPose();
            var targetPose = new RetargetPose();
            targetPose.SetRotation(0, AnimationQuaternion.AngleAxis(System.Math.PI / 4d, AnimationVector.Up));
            var target = new AnimationQuaternion[1];

            AnimationQuaternion source = AnimationQuaternion.AngleAxis(System.Math.PI / 2d, AnimationVector.Up);
            AnimationRetargeter.TransferChainRotations(new[] { source }, sourcePose, targetPose, target);

            // 45° + 90° = 135°
            AnimationVector rotated = AnimationQuaternion.Rotate(target[0], AnimationVector.Forward);
            Assert.That(rotated.X, Is.EqualTo(System.Math.Sqrt(0.5d)).Within(1e-6));
            Assert.That(rotated.Z, Is.EqualTo(-System.Math.Sqrt(0.5d)).Within(1e-6));
        }

        [Test]
        public void Transfer_BoneOffsets_UseReferenceAtOffset()
        {
            var sourcePose = new RetargetPose();
            var targetPose = new RetargetPose();
            sourcePose.SetRotation(3, AnimationQuaternion.AngleAxis(System.Math.PI, AnimationVector.Up));
            var target = new AnimationQuaternion[1];

            AnimationRetargeter.TransferChainRotations(new[] { AnimationQuaternion.Identity },
                sourcePose, targetPose, target, 3, 0);

            // 源参考转 180°，当前为 0° → 差量也是 180°
            AnimationVector rotated = AnimationQuaternion.Rotate(target[0], AnimationVector.Forward);
            Assert.That(rotated.X, Is.EqualTo(0d).Within(1e-6));
            Assert.That(rotated.Z, Is.EqualTo(-1d).Within(1e-6));
        }

        #endregion

        #region 链位置累积

        [Test]
        public void ComputeChainPositions_IdentityRotations_AccumulatesOffsets()
        {
            var offsets = new[] { new AnimationVector(0d, 0d, 1d), new AnimationVector(0d, 0d, 1d) };
            var positions = new AnimationVector[3];
            AnimationQuaternion identity = AnimationQuaternion.Identity;

            int count = AnimationRetargeter.ComputeChainPositions(AnimationVector.Zero, offsets, _ => identity,
                positions);

            Assert.That(count, Is.EqualTo(3));
            Assert.That(positions[1].Z, Is.EqualTo(1d).Within(1e-9));
            Assert.That(positions[2].Z, Is.EqualTo(2d).Within(1e-9));
        }

        [Test]
        public void ComputeChainPositions_Rotation_RotatesOffset()
        {
            var offsets = new[] { new AnimationVector(0d, 0d, 1d) };
            var positions = new AnimationVector[2];
            AnimationQuaternion quarter = AnimationQuaternion.AngleAxis(System.Math.PI / 2d, AnimationVector.Up);

            AnimationRetargeter.ComputeChainPositions(AnimationVector.Zero, offsets, _ => quarter, positions);

            Assert.That(positions[1].X, Is.EqualTo(1d).Within(1e-6));
            Assert.That(positions[1].Z, Is.EqualTo(0d).Within(1e-6));
        }

        #endregion

        #region 定义与整体重定向

        [Test]
        public void Retarget_WithChainMap_TransfersRotations()
        {
            var def = new IKRetargeterDef { Hash = AnimationHash.Compute("test.retargeter"), Name = "test" };
            def.AddChainMap(0, 0);

            AnimationQuaternion quarter = AnimationQuaternion.AngleAxis(System.Math.PI / 2d, AnimationVector.Up);
            var sourceChains = new[] { new[] { quarter } };
            var targetChains = new[] { new AnimationQuaternion[1] };

            bool ok = AnimationRetargeter.Retarget(def, sourceChains, targetChains);

            Assert.That(ok, Is.True);
            AnimationVector rotated = AnimationQuaternion.Rotate(targetChains[0][0], AnimationVector.Forward);
            Assert.That(rotated.X, Is.EqualTo(1d).Within(1e-6));
        }

        [Test]
        public void Retarget_WithoutChainMaps_ReturnsFalse()
        {
            var def = new IKRetargeterDef();
            var sourceChains = new[] { new[] { AnimationQuaternion.Identity } };
            var targetChains = new[] { new AnimationQuaternion[1] };

            Assert.That(AnimationRetargeter.Retarget(def, sourceChains, targetChains), Is.False);
        }

        [Test]
        public void Retarget_OutOfRangeChainMap_IsSkipped()
        {
            var def = new IKRetargeterDef();
            def.AddChainMap(5, 7);
            var sourceChains = new[] { new[] { AnimationQuaternion.Identity } };
            var targetChains = new[] { new AnimationQuaternion[1] };

            Assert.That(AnimationRetargeter.Retarget(def, sourceChains, targetChains), Is.False);
        }

        [Test]
        public void RetargetPose_SetRotation_GrowsWithIdentity()
        {
            var pose = new RetargetPose();
            pose.SetRotation(2, AnimationQuaternion.AngleAxis(System.Math.PI / 2d, AnimationVector.Up));

            Assert.That(pose.Count, Is.EqualTo(3));
            Assert.That(pose.GetRotation(0).W, Is.EqualTo(1d).Within(1e-9));
            Assert.That(pose.GetRotation(5).W, Is.EqualTo(1d).Within(1e-9));
        }

        #endregion
    }
}
