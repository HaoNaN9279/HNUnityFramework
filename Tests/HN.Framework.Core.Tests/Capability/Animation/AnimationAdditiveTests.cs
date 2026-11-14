using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Additive;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// Additive 混合数学与 Additive 层集合的单元测试。
    /// </summary>
    [TestFixture]
    public class AnimationAdditiveTests
    {
        #region 四元数

        [Test]
        public void Quaternion_Identity_DoesNotRotate()
        {
            AnimationVector rotated = AnimationQuaternion.Rotate(AnimationQuaternion.Identity, AnimationVector.Forward);

            Assert.That(rotated.X, Is.EqualTo(0d).Within(1e-9d));
            Assert.That(rotated.Z, Is.EqualTo(1d).Within(1e-9d));
        }

        [Test]
        public void Quaternion_AngleAxis_90DegreesAroundUp_TurnsForwardToRight()
        {
            AnimationQuaternion rotation = AnimationQuaternion.AngleAxis(System.Math.PI * 0.5d, AnimationVector.Up);

            AnimationVector rotated = AnimationQuaternion.Rotate(rotation, AnimationVector.Forward);

            Assert.That(rotated.X, Is.EqualTo(1d).Within(1e-9d));
            Assert.That(rotated.Y, Is.EqualTo(0d).Within(1e-9d));
            Assert.That(rotated.Z, Is.EqualTo(0d).Within(1e-9d));
        }

        [Test]
        public void Quaternion_Conjugate_IsInverseForUnitQuaternion()
        {
            AnimationQuaternion rotation = AnimationQuaternion.AngleAxis(0.3d, new AnimationVector(1d, 2d, 3d));

            AnimationQuaternion product = AnimationQuaternion.Multiply(rotation, rotation.Normalized.Conjugate);

            Assert.That(product.X, Is.EqualTo(0d).Within(1e-9d));
            Assert.That(product.Y, Is.EqualTo(0d).Within(1e-9d));
            Assert.That(product.Z, Is.EqualTo(0d).Within(1e-9d));
            Assert.That(product.W, Is.EqualTo(1d).Within(1e-9d));
        }

        [Test]
        public void Quaternion_Slerp_HalfwayGivesHalfAngle()
        {
            AnimationQuaternion from = AnimationQuaternion.Identity;
            AnimationQuaternion to = AnimationQuaternion.AngleAxis(System.Math.PI * 0.5d, AnimationVector.Up);

            AnimationQuaternion blended = AnimationQuaternion.Slerp(from, to, 0.5d);
            AnimationVector rotated = AnimationQuaternion.Rotate(blended, AnimationVector.Forward);

            Assert.That(rotated.X, Is.EqualTo(System.Math.Sin(System.Math.PI * 0.25d)).Within(1e-9d));
            Assert.That(rotated.Z, Is.EqualTo(System.Math.Cos(System.Math.PI * 0.25d)).Within(1e-9d));
        }

        #endregion

        #region 混合数学

        [Test]
        public void ApplyPosition_WeightedDelta()
        {
            AnimationVector result = AnimationAdditiveMath.ApplyPosition(
                AnimationVector.Zero,
                new AnimationVector(1d, 0d, 0d),
                new AnimationVector(3d, 0d, 0d),
                0.5d);

            Assert.That(result.X, Is.EqualTo(1d).Within(1e-9d));
        }

        [Test]
        public void ApplyRotation_HalfWeightHalvesDelta()
        {
            AnimationQuaternion reference = AnimationQuaternion.Identity;
            AnimationQuaternion additive = AnimationQuaternion.AngleAxis(System.Math.PI * 0.5d, AnimationVector.Up);

            AnimationQuaternion result = AnimationAdditiveMath.ApplyRotation(
                AnimationQuaternion.Identity, reference, additive, 0.5d);

            AnimationVector rotated = AnimationQuaternion.Rotate(result, AnimationVector.Forward);
            Assert.That(rotated.X, Is.EqualTo(System.Math.Sin(System.Math.PI * 0.25d)).Within(1e-9d));
        }

        [Test]
        public void ApplyScale_InterpolatesRatio()
        {
            AnimationVector result = AnimationAdditiveMath.ApplyScale(
                AnimationVector.One,
                new AnimationVector(2d, 2d, 2d),
                new AnimationVector(4d, 4d, 4d),
                0.5d);

            Assert.That(result.X, Is.EqualTo(1.5d).Within(1e-9d));
        }

        #endregion

        #region 层集合

        [Test]
        public void Layers_LimitFour()
        {
            var layers = new AnimationAdditiveLayers();

            for (int i = 1; i <= AnimationAdditiveMath.MaxLayers; i++)
            {
                Assert.That(layers.Set(i, 1d), Is.True);
            }

            Assert.That(layers.Set(99, 1d), Is.False);
            Assert.That(layers.Count, Is.EqualTo(AnimationAdditiveMath.MaxLayers));
        }

        [Test]
        public void Layers_UpdateExisting_ClampsWeight()
        {
            var layers = new AnimationAdditiveLayers();
            layers.Set(7, 0.2d, 3);

            bool updated = layers.Set(7, 1.5d, 4);

            Assert.That(updated, Is.True);
            Assert.That(layers.Count, Is.EqualTo(1));

            var buffer = new System.Collections.Generic.List<AnimationAdditiveLayerSnapshot>();
            layers.CopyTo(buffer);
            Assert.That(buffer[0].Weight, Is.EqualTo(1d).Within(1e-9d));
            Assert.That(buffer[0].MaskId, Is.EqualTo(4));
        }

        [Test]
        public void Layers_RemoveAndClear()
        {
            var layers = new AnimationAdditiveLayers();
            layers.Set(1, 1d);
            layers.Set(2, 1d);

            Assert.That(layers.Remove(1), Is.True);
            Assert.That(layers.Remove(1), Is.False);
            Assert.That(layers.Count, Is.EqualTo(1));

            layers.Clear();
            Assert.That(layers.Count, Is.EqualTo(0));
        }

        #endregion

        #region 实例集成

        [Test]
        public void Instance_PublishesAdditiveLayers()
        {
            var machine = new AnimationStateMachineDef
            {
                Hash = AnimationHash.Compute("additive_machine"),
                Name = "additive",
            };
            machine.AddState(new AnimationStateDef
            {
                Hash = AnimationHash.Compute("additive_idle"),
                Name = "idle",
                Duration = 1d,
                Loop = true,
            });
            machine.DefaultStateHash = machine.States[0].Hash;

            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(machine);

            Assert.That(instance.SetAdditiveLayer(5, 0.5d, 2), Is.True);
            instance.Tick(0.1d);

            Assert.That(instance.Snapshot.Additives.Count, Is.EqualTo(1));
            Assert.That(instance.Snapshot.Additives[0].ClipHash, Is.EqualTo(5));
            Assert.That(instance.Snapshot.Additives[0].Weight, Is.EqualTo(0.5d).Within(1e-9d));
            Assert.That(instance.Snapshot.Additives[0].MaskId, Is.EqualTo(2));

            Assert.That(instance.RemoveAdditiveLayer(5), Is.True);
            instance.Tick(0.1d);
            Assert.That(instance.Snapshot.Additives.Count, Is.EqualTo(0));
        }

        [Test]
        public void Instance_ClearAdditiveLayers_EmptiesSnapshot()
        {
            var machine = new AnimationStateMachineDef
            {
                Hash = AnimationHash.Compute("additive_clear_machine"),
                Name = "additive_clear",
            };
            machine.AddState(new AnimationStateDef
            {
                Hash = AnimationHash.Compute("additive_clear_idle"),
                Name = "idle",
                Duration = 1d,
                Loop = true,
            });
            machine.DefaultStateHash = machine.States[0].Hash;

            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(machine);
            instance.SetAdditiveLayer(8, 1d);
            instance.Tick(0.1d);
            Assert.That(instance.Snapshot.Additives.Count, Is.EqualTo(1));

            instance.ClearAdditiveLayers();
            instance.Tick(0.1d);

            Assert.That(instance.Snapshot.Additives.Count, Is.EqualTo(0));
        }

        #endregion
    }
}
