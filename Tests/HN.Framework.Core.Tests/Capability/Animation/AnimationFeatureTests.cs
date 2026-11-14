using System.Collections.Generic;
using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Compression;
using HN.Framework.Core.Level.Logic.Animation.ControlRig;
using HN.Framework.Core.Level.Logic.Animation.Facial;
using HN.Framework.Core.Level.Logic.Animation.Net;
using HN.Framework.Core.Level.Logic.Animation.Procedural;
using HN.Framework.Core.Level.Logic.Animation.Psd;
using HN.Framework.Core.Level.Logic.Animation.Secondary;
using HN.Framework.Core.Level.Logic.Animation.Skeleton2D;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// 动画模块各特性（压缩、网络、PSD、2D 骨骼、ControlRig、二次动力学、程序化、表情）的单元测试。
    /// </summary>
    [TestFixture]
    public class AnimationFeatureTests
    {
        #region 压缩

        [Test]
        public void Compression_QuaternionRoundTrip()
        {
            const double x = 0.5d, y = 0.5d, z = 0.5d, w = 0.5d;

            AnimationCompression.CompressQuaternion(x, y, z, w, out short a, out short b, out short c, out byte largest);
            AnimationCompression.DecompressQuaternion(a, b, c, largest, out double rx, out double ry, out double rz, out double rw);

            double dot = rx * x + ry * y + rz * z + rw * w;
            Assert.That(System.Math.Abs(dot), Is.EqualTo(1d).Within(1e-2d));
        }

        [Test]
        public void Compression_QuantizeRange_RoundTrip()
        {
            short quantized = AnimationCompression.QuantizeRange(0.5d, 0d, 1d);
            double restored = AnimationCompression.DequantizeRange(quantized, 0d, 1d);

            Assert.That(restored, Is.EqualTo(0.5d).Within(1e-4d));
        }

        [Test]
        public void Compression_QuantizeTime_RoundTrip()
        {
            ushort quantized = AnimationCompression.QuantizeTime(0.5d, 2d);
            double restored = AnimationCompression.DequantizeTime(quantized, 2d);

            Assert.That(restored, Is.EqualTo(0.5d).Within(1e-4d));
        }

        [Test]
        public void Compression_ReduceScalarKeys_RemovesRedundantKeys()
        {
            var keys = new List<AnimationScalarKey>
            {
                new AnimationScalarKey(0d, 0d),
                new AnimationScalarKey(0.25d, 0.25d),
                new AnimationScalarKey(0.5d, 0.5d),
                new AnimationScalarKey(0.75d, 0.75d),
                new AnimationScalarKey(1d, 1d),
            };

            List<AnimationScalarKey> reduced = AnimationCompression.ReduceScalarKeys(keys, 1e-3d);

            Assert.That(reduced.Count, Is.LessThan(keys.Count));
            Assert.That(reduced[0].Time, Is.EqualTo(0d).Within(1e-9d));
            Assert.That(reduced[reduced.Count - 1].Time, Is.EqualTo(1d).Within(1e-9d));
        }

        #endregion

        #region 网络

        [Test]
        public void Net_QuantizeAndApply_RoundTrip()
        {
            var snapshot = new AnimationStateSnapshot
            {
                DominantStateHash = 1234,
                NormalizedTime = 0.5d,
                Speed = 1d,
            };

            AnimationNetState net = AnimationNetCodec.Quantize(snapshot);
            var restored = new AnimationStateSnapshot();
            AnimationNetCodec.Apply(net, restored);

            Assert.That(restored.DominantStateHash, Is.EqualTo(1234));
            Assert.That(restored.NormalizedTime, Is.EqualTo(0.5d).Within(1e-3d));
        }

        [Test]
        public void Net_WriteRead_RoundTrip()
        {
            var state = new AnimationNetState
            {
                StateHash = 42,
                NormalizedTime = 12345,
                Speed = 64,
                Flags = 3,
            };

            var buffer = new byte[AnimationNetState.SizeInBytes];
            int written = AnimationNetCodec.Write(state, buffer, 0);
            AnimationNetState read = AnimationNetCodec.Read(buffer, 0);

            Assert.That(written, Is.EqualTo(AnimationNetState.SizeInBytes));
            Assert.That(read.StateHash, Is.EqualTo(state.StateHash));
            Assert.That(read.NormalizedTime, Is.EqualTo(state.NormalizedTime));
            Assert.That(read.Speed, Is.EqualTo(state.Speed));
            Assert.That(read.Loop, Is.True);
            Assert.That(read.IsTransitioning, Is.True);
        }

        [Test]
        public void Net_Extrapolate_WrapsWhenLooping()
        {
            double phase = AnimationNetCodec.Extrapolate(0.9d, 1d, 0.2d, true);

            Assert.That(phase, Is.EqualTo(0.1d).Within(1e-9d));
        }

        [Test]
        public void Net_Sender_SendsFirstFrame()
        {
            var sender = new AnimationStateSender();
            var snapshot = new AnimationStateSnapshot { DominantStateHash = 7, NormalizedTime = 0.1d };

            bool shouldSend = sender.ShouldSend(snapshot, 1d / 60d, out AnimationNetState state);

            Assert.That(shouldSend, Is.True);
            Assert.That(state.StateHash, Is.EqualTo(7));
        }

        #endregion

        #region PSD

        [Test]
        public void Psd_RbfWeights_SumToOne()
        {
            var interpolator = new PsdInterpolator
            {
                Hash = 1,
                DriverJoints = new[] { 0 },
                Radius = 1d,
            };
            interpolator.AddKey(new[] { 0d }, new[] { 1d, 0d });
            interpolator.AddKey(new[] { 1d }, new[] { 0d, 1d });

            var weights = new double[2];
            PsdEvaluator.ComputeWeights(interpolator, new[] { 0d }, weights);

            Assert.That(weights[0], Is.EqualTo(1d).Within(1e-6d));
            Assert.That(weights[1], Is.EqualTo(0d).Within(1e-6d));
        }

        [Test]
        public void Psd_EvaluatePose_BlendsTargets()
        {
            var interpolator = new PsdInterpolator
            {
                Hash = 2,
                DriverJoints = new[] { 0 },
                Radius = 1d,
            };
            interpolator.AddKey(new[] { 0d }, new[] { 1d });
            interpolator.AddKey(new[] { 1d }, new[] { 0d });

            var pose = new double[1];
            PsdEvaluator.EvaluatePose(interpolator, new[] { 0d }, pose);

            Assert.That(pose[0], Is.EqualTo(1d).Within(1e-6d));
        }

        [Test]
        public void Psd_CorrectiveShape_EmitsBlendShapeWeight()
        {
            var config = new PsdConfig { Hash = 3, Name = "psd" };
            var interpolator = new PsdInterpolator
            {
                Hash = 4,
                DriverJoints = new[] { 0 },
                Radius = 1d,
            };
            interpolator.AddKey(new[] { 0d }, new[] { 0d });
            config.Interpolators.Add(interpolator);
            config.CorrectiveShapes.Add(new CorrectiveShape
            {
                InterpolatorIndex = 0,
                BlendShapeIndex = 9,
                Scale = 2d,
                Threshold = 0.5d,
            });

            var weights = new Dictionary<int, double>();
            PsdEvaluator.EvaluateCorrectiveShapes(config, new[] { 0d }, weights);

            Assert.That(weights.ContainsKey(9), Is.True);
            Assert.That(weights[9], Is.GreaterThan(0d));
        }

        #endregion

        #region 2D 骨骼

        [Test]
        public void Skeleton2D_Evaluate_AppliesTimeline()
        {
            var data = new Skeleton2DData { Hash = 1 };
            data.Bones.Add(new Skeleton2DBone { Name = "root" });

            var animation = new Skeleton2DAnimation { Hash = 2, Name = "wave", Duration = 1d, Loop = true };
            var rotate = new Skeleton2DTimeline { Type = Skeleton2DTimelineType.Rotate, TargetIndex = 0 };
            rotate.AddKey(0d, 0d);
            rotate.AddKey(1d, 90d);
            animation.Timelines.Add(rotate);
            data.Animations.Add(animation);

            Skeleton2DEvaluator.Evaluate(data, animation, 0.5d);

            Assert.That(data.Bones[0].Rotation, Is.EqualTo(45d).Within(1e-6d));
        }

        [Test]
        public void Skeleton2D_WorldTransforms_AccumulateParents()
        {
            var data = new Skeleton2DData { Hash = 3 };
            data.Bones.Add(new Skeleton2DBone { Name = "root", X = 2d, Y = 0d });
            data.Bones.Add(new Skeleton2DBone { Name = "child", ParentIndex = 0, X = 1d, Y = 0d });

            var worldX = new double[2];
            var worldY = new double[2];
            var worldRot = new double[2];
            Skeleton2DEvaluator.ComputeWorldTransforms(data, worldX, worldY, worldRot);

            Assert.That(worldX[0], Is.EqualTo(2d).Within(1e-9d));
            Assert.That(worldX[1], Is.EqualTo(3d).Within(1e-9d));
        }

        #endregion

        #region ControlRig

        [Test]
        public void ControlRig_ForwardSolve_AppliesParentTransform()
        {
            var graph = new ControlRigGraph();
            graph.AddControl(new ControlRigControl
            {
                Name = "root",
                Space = ControlSpace.World,
                LocalPosition = new AnimationVector(1d, 0d, 0d),
            });
            graph.AddControl(new ControlRigControl
            {
                Name = "child",
                ParentIndex = 0,
                Space = ControlSpace.Parent,
                LocalPosition = new AnimationVector(0d, 2d, 0d),
            });

            ControlRigEvaluator.ForwardSolve(graph);

            Assert.That(graph.Controls[0].WorldPosition.X, Is.EqualTo(1d).Within(1e-9d));
            Assert.That(graph.Controls[1].WorldPosition.X, Is.EqualTo(1d).Within(1e-9d));
            Assert.That(graph.Controls[1].WorldPosition.Y, Is.EqualTo(2d).Within(1e-9d));
        }

        #endregion

        #region 二次动力学

        [Test]
        public void Secondary_GravityPullsChainDown()
        {
            var chain = new DynamicBoneChain
            {
                RootBone = 0,
                BoneIndices = new[] { 0, 1, 2 },
            };
            chain.Params.Stiffness = 0.1d;
            chain.Params.Damping = 0.5d;
            chain.Initialize(new[]
            {
                AnimationVector.Zero,
                new AnimationVector(0d, -1d, 0d),
                new AnimationVector(0d, -2d, 0d),
            });

            chain.Step(1d / 60d, AnimationVector.Zero, null);

            AnimationVector tip = chain.GetPosition(chain.JointCount - 1);
            Assert.That(tip.Y, Is.LessThanOrEqualTo(-1.99d));
        }

        [Test]
        public void Secondary_SphereCollider_PushesOut()
        {
            var collider = new SphereBoneCollider
            {
                Center = AnimationVector.Zero,
                Radius = 1d,
            };
            var position = new AnimationVector(0.2d, 0d, 0d);

            collider.Resolve(ref position, 0d);

            Assert.That(position.Magnitude, Is.GreaterThanOrEqualTo(1d - 1e-6d));
        }

        #endregion

        #region 程序化

        [Test]
        public void Procedural_Sine_IsBounded()
        {
            ProceduralWave wave = ProceduralWave.Sine(1d, 1d);

            for (double t = 0d; t <= 2d; t += 0.1d)
            {
                Assert.That(wave.Evaluate(t), Is.InRange(-1.0001d, 1.0001d));
            }

            Assert.That(wave.Evaluate(0d), Is.EqualTo(0d).Within(1e-9d));
        }

        [Test]
        public void Procedural_SpringStep_ConvergesToTarget()
        {
            double value = 0d;
            double velocity = 0d;

            for (int i = 0; i < 120; i++)
            {
                ProceduralWave.StepSpring(ref value, ref velocity, 1d, 120d, 1d / 60d);
            }

            Assert.That(value, Is.EqualTo(1d).Within(1e-2d));
        }

        [Test]
        public void Procedural_AdditiveStack_SamplesOffsets()
        {
            var stack = new ProceduralAdditiveStack();
            stack.Add(new ProceduralBoneOffset
            {
                BoneIndex = 3,
                Channel = ProceduralChannel.RotateX,
                Wave = ProceduralWave.Sine(1d, 1d),
            });

            IReadOnlyList<ProceduralSample> samples = stack.Sample(0.25d);

            Assert.That(samples.Count, Is.EqualTo(1));
            Assert.That(samples[0].BoneIndex, Is.EqualTo(3));
            Assert.That(samples[0].Channel, Is.EqualTo(ProceduralChannel.RotateX));
        }

        [Test]
        public void Procedural_Recoil_DecaysToZero()
        {
            var recoil = new ProceduralRecoil();
            recoil.Kick();
            double peak = recoil.Rotation;

            for (int i = 0; i < 300; i++)
            {
                recoil.Step(1d / 60d);
            }

            Assert.That(peak, Is.Not.EqualTo(0d));
            Assert.That(System.Math.Abs(recoil.Rotation), Is.LessThan(1e-3d));
        }

        #endregion

        #region 表情

        [Test]
        public void Facial_ExpressionWeightedBlend()
        {
            var expression = new FacialExpression { Hash = 1, Name = "smile" };
            expression.Set(5, 1d);
            expression.Set(6, 0.5d);

            var mixer = new FacialMixer();
            mixer.AddExpression(expression, 0.5d);
            IReadOnlyDictionary<int, double> result = mixer.Consume();

            Assert.That(result[5], Is.EqualTo(0.5d).Within(1e-9d));
            Assert.That(result[6], Is.EqualTo(0.25d).Within(1e-9d));
        }

        [Test]
        public void Facial_VisemeWeights()
        {
            var map = new VisemeMap();
            map.Set(Viseme.Aa, 3, 1d);

            var mixer = new FacialMixer();
            mixer.AddViseme(map, Viseme.Aa, 0.8d);
            IReadOnlyDictionary<int, double> result = mixer.Consume();

            Assert.That(result[3], Is.EqualTo(0.8d).Within(1e-9d));
        }

        #endregion
    }
}
