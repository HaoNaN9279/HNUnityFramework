using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.ControlRig;
using HN.Framework.Core.Level.Logic.Animation.Skeleton2D;
using HN.Framework.Unity.Level.View.Animation.ControlRig;
using HN.Framework.Unity.Level.View.Animation.Skeleton2D;
using NUnit.Framework;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Level.View.Animation
{
    /// <summary>
    /// ControlRig 驱动与 2D 骨骼渲染组件测试。
    /// </summary>
    [TestFixture]
    public class AnimationRigSkeleton2DViewTests
    {
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("AnimationRigTestRoot");
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }
        }

        [Test]
        public void ControlRigDriver_Solve_WritesControlTarget()
        {
            var bone = new GameObject("bone");
            bone.transform.SetParent(_root.transform, false);
            bone.transform.position = new Vector3(5f, 0f, 0f);

            var target = new GameObject("target");
            target.transform.SetParent(_root.transform, false);

            var host = new GameObject("rig");
            host.transform.SetParent(_root.transform, false);
            ControlRigDriver driver = host.AddComponent<ControlRigDriver>();

            var graph = new ControlRigGraph();
            graph.AddControl(new ControlRigControl
            {
                Name = "hand",
                Space = ControlSpace.Bone,
                BoneIndex = 0,
                LocalPosition = new AnimationVector(0d, 1d, 0d),
            });

            driver.Bones = new[] { bone.transform };
            driver.ControlTargets = new[] { target.transform };
            driver.SetGraph(graph);

            Assert.That(driver.Solve(), Is.True);
            Assert.That(target.transform.position.x, Is.EqualTo(5f).Within(1e-4f));
            Assert.That(target.transform.position.y, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void ControlRigDriver_WithoutGraph_ReturnsFalse()
        {
            var host = new GameObject("rig-empty");
            host.transform.SetParent(_root.transform, false);
            ControlRigDriver driver = host.AddComponent<ControlRigDriver>();

            Assert.That(driver.Solve(), Is.False);
            Assert.That(driver.Graph, Is.Null);
        }

        [Test]
        public void Skeleton2DRenderer_Apply_BuildsTriangleMesh()
        {
            var host = new GameObject("skeleton");
            host.transform.SetParent(_root.transform, false);
            Skeleton2DRenderer renderer = host.AddComponent<Skeleton2DRenderer>();
            renderer.SetData(CreateTriangleSkeleton(out int animationHash));

            var state = new Skeleton2DState { AnimHash = animationHash, NormalizedTime = 0.5d, Loop = true };

            Assert.That(renderer.Apply(state), Is.True);
            Assert.That(renderer.VertexCount, Is.EqualTo(3));
            Assert.That(renderer.Mesh.triangles.Length, Is.EqualTo(3));
        }

        [Test]
        public void Skeleton2DRenderer_Culled_DoesNotRebuild()
        {
            var host = new GameObject("skeleton-culled");
            host.transform.SetParent(_root.transform, false);
            Skeleton2DRenderer renderer = host.AddComponent<Skeleton2DRenderer>();
            renderer.SetData(CreateTriangleSkeleton(out int animationHash));
            renderer.SetLod(AnimationLodLevel.Culled);

            var state = new Skeleton2DState { AnimHash = animationHash, NormalizedTime = 0d, Loop = true };

            Assert.That(renderer.Apply(state), Is.False);
            Assert.That(renderer.VertexCount, Is.EqualTo(0));
        }

        private static Skeleton2DData CreateTriangleSkeleton(out int animationHash)
        {
            var data = new Skeleton2DData();
            data.Bones.Add(new Skeleton2DBone { Name = "root", X = 0d, Y = 0d, Rotation = 0d });

            data.Attachments.Add(new Skeleton2DMeshAttachment
            {
                Name = "tri",
                VertexCount = 3,
                Vertices = new[] { 0d, 0d, 1d, 0d, 0d, 1d },
                Bones = new[] { 0, -1, -1, -1, 0, -1, -1, -1, 0, -1, -1, -1 },
                Weights = new[] { 1d, 0d, 0d, 0d, 1d, 0d, 0d, 0d, 1d, 0d, 0d, 0d },
            });

            data.Slots.Add(new Skeleton2DSlot { Name = "mesh", BoneIndex = 0, DrawOrder = 0, AttachmentIndex = 0 });

            var animation = new Skeleton2DAnimation { Hash = AnimationHash.Compute("idle"), Name = "idle", Duration = 1d, Loop = true };
            data.Animations.Add(animation);
            animationHash = animation.Hash;
            return data;
        }
    }
}
