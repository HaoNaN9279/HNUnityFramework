using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.ControlRig;
using HN.Framework.Core.Level.Logic.Animation.Skeleton2D;
using NUnit.Framework;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// ControlRig 编译期求解计划与 2D 骨骼网格构建测试（文档 21 / 06）。
    /// </summary>
    [TestFixture]
    public class AnimationRigSkeleton2DTests
    {
        #region ControlRig 编译

        [Test]
        public void Compile_ParentFirst_OrderIsTopological()
        {
            var graph = new ControlRigGraph();

            // 故意先加入子控制点，验证编译器会重排
            var child = new ControlRigControl
            {
                Name = "child",
                ParentIndex = 1,
                Space = ControlSpace.Parent,
                LocalPosition = new AnimationVector(0d, 1d, 0d),
            };
            var root = new ControlRigControl
            {
                Name = "root",
                Space = ControlSpace.World,
                LocalPosition = new AnimationVector(1d, 0d, 0d),
            };

            int childIndex = graph.AddControl(child);
            int rootIndex = graph.AddControl(root);

            ControlRigPlan plan = ControlRigCompiler.Compile(graph);

            Assert.That(plan.Count, Is.EqualTo(2));
            Assert.That(plan.HasCycle, Is.False);
            Assert.That(plan.Steps[0].ControlIndex, Is.EqualTo(rootIndex));
            Assert.That(plan.Steps[1].ControlIndex, Is.EqualTo(childIndex));
            Assert.That(plan.Steps[1].ParentIndex, Is.EqualTo(rootIndex));
        }

        [Test]
        public void Compile_CyclicParents_FlagsCycleAndKeepsDeterminism()
        {
            var graph = new ControlRigGraph();
            var first = new ControlRigControl { Name = "a", ParentIndex = 1, Space = ControlSpace.Parent };
            var second = new ControlRigControl { Name = "b", ParentIndex = 0, Space = ControlSpace.Parent };
            graph.AddControl(first);
            graph.AddControl(second);

            ControlRigPlan plan = ControlRigCompiler.Compile(graph);

            Assert.That(plan.HasCycle, Is.True);
            Assert.That(plan.Count, Is.EqualTo(2));
            Assert.That(plan.Steps[0].ParentIndex, Is.EqualTo(-1));
            Assert.That(plan.Steps[1].ParentIndex, Is.EqualTo(-1));
        }

        [Test]
        public void ForwardSolve_ParentSpace_AppliesParentRotation()
        {
            var graph = new ControlRigGraph();
            var root = new ControlRigControl
            {
                Name = "root",
                Space = ControlSpace.World,
                LocalPosition = new AnimationVector(1d, 0d, 0d),
                LocalRotation = AnimationQuaternion.AngleAxis(System.Math.PI * 0.5d, AnimationVector.Up),
            };
            int rootIndex = graph.AddControl(root);
            var child = new ControlRigControl
            {
                Name = "child",
                ParentIndex = rootIndex,
                Space = ControlSpace.Parent,
                LocalPosition = new AnimationVector(1d, 0d, 0d),
            };
            graph.AddControl(child);

            ControlRigPlan plan = ControlRigCompiler.Compile(graph);
            ControlRigCompiler.ForwardSolve(plan, graph);

            // 父点绕 Y 轴转 90° 后，(1,0,0) → (0,0,-1)
            Assert.That(child.WorldPosition.X, Is.EqualTo(1d).Within(1e-6));
            Assert.That(child.WorldPosition.Y, Is.EqualTo(0d).Within(1e-6));
            Assert.That(child.WorldPosition.Z, Is.EqualTo(-1d).Within(1e-6));
        }

        [Test]
        public void ForwardSolve_BoneSpace_UsesBoneTransform()
        {
            var graph = new ControlRigGraph();
            var control = new ControlRigControl
            {
                Name = "hand",
                Space = ControlSpace.Bone,
                BoneIndex = 0,
                LocalPosition = new AnimationVector(0d, 1d, 0d),
            };
            int index = graph.AddControl(control);
            Assert.That(index, Is.EqualTo(0));

            var bonePositions = new List<AnimationVector> { new AnimationVector(5d, 0d, 0d) };
            var boneRotations = new List<AnimationQuaternion> { AnimationQuaternion.Identity };

            ControlRigPlan plan = ControlRigCompiler.Compile(graph);
            ControlRigCompiler.ForwardSolve(plan, graph, bonePositions, boneRotations);

            Assert.That(control.WorldPosition.X, Is.EqualTo(5d).Within(1e-6));
            Assert.That(control.WorldPosition.Y, Is.EqualTo(1d).Within(1e-6));
        }

        [Test]
        public void Spring_ConvergesToTarget()
        {
            var spring = new ControlRigSpring();
            spring.Reset(new AnimationVector(0d, 0d, 0d));

            for (int i = 0; i < 600; i++)
            {
                spring.Step(new AnimationVector(1d, 0d, 0d), 1d / 60d);
            }

            Assert.That(spring.Position.X, Is.EqualTo(1d).Within(0.01d));
        }

        [Test]
        public void Spring_ZeroDeltaTime_DoesNotMove()
        {
            var spring = new ControlRigSpring();
            spring.Reset(new AnimationVector(0d, 0d, 0d));

            spring.Step(new AnimationVector(10d, 0d, 0d), 0d);

            Assert.That(spring.Position.X, Is.EqualTo(0d).Within(1e-9));
        }

        #endregion

        #region 2D 网格构建

        [Test]
        public void Mesh_SingleTriangle_IsSkinnedByBone()
        {
            Skeleton2DData data = CreateTriangleSkeleton(10d, 20d);
            var worldX = new double[] { 10d };
            var worldY = new double[] { 20d };
            var worldRotation = new double[] { 0d };

            Skeleton2DMeshOutput output = Skeleton2DMeshBuilder.Build(data, worldX, worldY, worldRotation);

            Assert.That(output.VertexCount, Is.EqualTo(3));
            Assert.That(output.Indices.Length, Is.EqualTo(3));
            Assert.That(output.Vertices[0].X, Is.EqualTo(10d).Within(1e-6));
            Assert.That(output.Vertices[0].Y, Is.EqualTo(20d).Within(1e-6));
            Assert.That(output.Vertices[1].X, Is.EqualTo(11d).Within(1e-6));
            Assert.That(output.Vertices[2].Y, Is.EqualTo(21d).Within(1e-6));
        }

        [Test]
        public void Mesh_BoneRotation_IsApplied()
        {
            Skeleton2DData data = CreateTriangleSkeleton(0d, 0d);
            var worldX = new double[] { 0d };
            var worldY = new double[] { 0d };
            var worldRotation = new double[] { System.Math.PI * 0.5d };

            Skeleton2DMeshOutput output = Skeleton2DMeshBuilder.Build(data, worldX, worldY, worldRotation);

            // (1,0) 逆时针 90° → (0,1)
            Assert.That(output.Vertices[1].X, Is.EqualTo(0d).Within(1e-6));
            Assert.That(output.Vertices[1].Y, Is.EqualTo(1d).Within(1e-6));
        }

        [Test]
        public void Mesh_NoWeights_FallsBackToLocalVertices()
        {
            Skeleton2DData data = CreateTriangleSkeleton(100d, 100d);
            Skeleton2DMeshAttachment attachment = data.Attachments[0];
            for (int i = 0; i < attachment.Weights.Length; i++)
            {
                attachment.Weights[i] = 0d;
            }

            var worldX = new double[] { 100d };
            var worldY = new double[] { 100d };
            var worldRotation = new double[] { 0d };

            Skeleton2DMeshOutput output = Skeleton2DMeshBuilder.Build(data, worldX, worldY, worldRotation);

            Assert.That(output.Vertices[1].X, Is.EqualTo(1d).Within(1e-6));
            Assert.That(output.Vertices[1].Y, Is.EqualTo(0d).Within(1e-6));
        }

        [Test]
        public void Mesh_SlotWithoutAttachment_ProducesNoVertices()
        {
            var data = new Skeleton2DData();
            data.Bones.Add(new Skeleton2DBone { Name = "root" });
            data.Slots.Add(new Skeleton2DSlot { Name = "empty", BoneIndex = 0, AttachmentIndex = -1 });

            var worldX = new double[] { 0d };
            var worldY = new double[] { 0d };
            var worldRotation = new double[] { 0d };

            Skeleton2DMeshOutput output = Skeleton2DMeshBuilder.Build(data, worldX, worldY, worldRotation);

            Assert.That(output.VertexCount, Is.EqualTo(0));
            Assert.That(output.Indices.Length, Is.EqualTo(0));
        }

        [Test]
        public void Mesh_SlotsAreSortedByDrawOrder()
        {
            var data = new Skeleton2DData();
            data.Bones.Add(new Skeleton2DBone { Name = "root" });

            Skeleton2DMeshAttachment near = CreateAttachment(0d, 0d);
            Skeleton2DMeshAttachment far = CreateAttachment(50d, 0d);
            data.Attachments.Add(near);   // 索引 0
            data.Attachments.Add(far);    // 索引 1

            // DrawOrder 大的后渲染：先输出 far
            data.Slots.Add(new Skeleton2DSlot { Name = "near", BoneIndex = 0, DrawOrder = 0, AttachmentIndex = 0 });
            data.Slots.Add(new Skeleton2DSlot { Name = "far", BoneIndex = 0, DrawOrder = 1, AttachmentIndex = 1 });

            var worldX = new double[] { 0d };
            var worldY = new double[] { 0d };
            var worldRotation = new double[] { 0d };

            Skeleton2DMeshOutput output = Skeleton2DMeshBuilder.Build(data, worldX, worldY, worldRotation);

            Assert.That(output.VertexCount, Is.EqualTo(6));
            Assert.That(output.Vertices[0].X, Is.EqualTo(0d).Within(1e-6));
            Assert.That(output.Vertices[3].X, Is.EqualTo(50d).Within(1e-6));
            Assert.That(output.Indices[3], Is.EqualTo(3));
        }

        [Test]
        public void Evaluator_AppliesTimelineAndComputesWorldTransforms()
        {
            var data = new Skeleton2DData();
            data.Bones.Add(new Skeleton2DBone { Name = "root", X = 1d, Y = 2d, Rotation = 0d });

            var animation = new Skeleton2DAnimation { Hash = 1, Name = "run", Duration = 1d, Loop = true };
            var timeline = new Skeleton2DTimeline { Type = Skeleton2DTimelineType.Translate, TargetIndex = 0 };
            timeline.AddKey(0d, 10d);
            timeline.AddKey(1d, 20d);
            animation.Timelines.Add(timeline);
            data.Animations.Add(animation);

            Skeleton2DEvaluator.Evaluate(data, animation, 0.5d);

            var worldX = new double[1];
            var worldY = new double[1];
            var worldRotation = new double[1];
            Skeleton2DEvaluator.ComputeWorldTransforms(data, worldX, worldY, worldRotation);

            // 时间轴 Translation 覆盖 X，Y 保留绑定值
            Assert.That(worldX[0], Is.EqualTo(15d).Within(1e-6));
            Assert.That(worldY[0], Is.EqualTo(2d).Within(1e-6));
        }

        private static Skeleton2DData CreateTriangleSkeleton(double x, double y)
        {
            var data = new Skeleton2DData();
            data.Bones.Add(new Skeleton2DBone { Name = "root", X = x, Y = y, Rotation = 0d });

            Skeleton2DMeshAttachment attachment = CreateAttachment(0d, 0d);
            data.Attachments.Add(attachment);
            data.Slots.Add(new Skeleton2DSlot { Name = "mesh", BoneIndex = 0, DrawOrder = 0, AttachmentIndex = 0 });
            return data;
        }

        private static Skeleton2DMeshAttachment CreateAttachment(double offsetX, double offsetY)
        {
            var attachment = new Skeleton2DMeshAttachment
            {
                Name = "tri",
                VertexCount = 3,
                Vertices = new[]
                {
                    offsetX, offsetY,
                    offsetX + 1d, offsetY,
                    offsetX, offsetY + 1d,
                },
                Bones = new[] { 0, -1, -1, -1, 0, -1, -1, -1, 0, -1, -1, -1 },
                Weights = new[] { 1d, 0d, 0d, 0d, 1d, 0d, 0d, 0d, 1d, 0d, 0d, 0d },
            };
            return attachment;
        }

        #endregion
    }
}
