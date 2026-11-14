using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Unity.Level.View.Animation.Lod;
using NUnit.Framework;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Level.View.Animation
{
    /// <summary>
    /// 骨骼 LOD 裁剪测试（文档 04：末端骨骼剔除并重定向到可见祖先）。
    /// </summary>
    [TestFixture]
    public class AnimationSkeletonLodApplierTests
    {
        private GameObject _root;
        private Transform _core;
        private Transform _secondary;
        private Transform _terminal;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("RigRoot");
            _core = CreateBone("Hips", _root.transform);
            _secondary = CreateBone("UpperArm", _core);
            _terminal = CreateBone("Finger", _secondary);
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
        public void SetLod_Full_KeepsOriginalBones()
        {
            AnimationSkeletonLodApplier applier = CreateApplier(out SkinnedMeshRenderer renderer);

            applier.SetLod(AnimationLodLevel.Full);

            Assert.That(renderer.bones.Length, Is.EqualTo(3));
            Assert.That(renderer.bones[2], Is.EqualTo(_terminal));
        }

        [Test]
        public void SetLod_Reduced_RemapsTerminalBoneToParent()
        {
            AnimationSkeletonLodApplier applier = CreateApplier(out SkinnedMeshRenderer renderer);

            applier.SetLod(AnimationLodLevel.Reduced);

            Assert.That(renderer.bones.Length, Is.EqualTo(3));
            Assert.That(renderer.bones[0], Is.EqualTo(_core));
            Assert.That(renderer.bones[1], Is.EqualTo(_secondary));
            Assert.That(renderer.bones[2], Is.EqualTo(_secondary), "末端骨骼应重定向到可见的次末端骨骼");
        }

        [Test]
        public void SetLod_Simplified_RemapsToCoreBone()
        {
            AnimationSkeletonLodApplier applier = CreateApplier(out SkinnedMeshRenderer renderer);

            applier.SetLod(AnimationLodLevel.Simplified);

            Assert.That(renderer.bones[1], Is.EqualTo(_core));
            Assert.That(renderer.bones[2], Is.EqualTo(_core));
        }

        [Test]
        public void SetLod_RestoreFull_RevertsMapping()
        {
            AnimationSkeletonLodApplier applier = CreateApplier(out SkinnedMeshRenderer renderer);
            applier.SetLod(AnimationLodLevel.Simplified);

            applier.SetLod(AnimationLodLevel.Full);

            Assert.That(renderer.bones[1], Is.EqualTo(_secondary));
            Assert.That(renderer.bones[2], Is.EqualTo(_terminal));
        }

        [Test]
        public void Configure_WithoutTierData_DoesNothing()
        {
            AnimationSkeletonLodApplier applier = CreateApplier(out SkinnedMeshRenderer renderer);

            applier.Configure(renderer, new AnimationBoneLodTier[0], new bool[0]);
            applier.SetLod(AnimationLodLevel.Simplified);

            Assert.That(applier.IsReady, Is.False);
            Assert.That(renderer.bones[2], Is.EqualTo(_terminal));
        }

        private AnimationSkeletonLodApplier CreateApplier(out SkinnedMeshRenderer renderer)
        {
            var host = new GameObject("skinned");
            host.transform.SetParent(_root.transform, false);
            renderer = host.AddComponent<SkinnedMeshRenderer>();
            renderer.bones = new[] { _core, _secondary, _terminal };

            AnimationSkeletonLodApplier applier = host.AddComponent<AnimationSkeletonLodApplier>();
            applier.Configure(
                renderer,
                new[]
                {
                    AnimationBoneLodTier.Core,
                    AnimationBoneLodTier.Secondary,
                    AnimationBoneLodTier.Terminal,
                },
                new[] { false, false, false });
            return applier;
        }

        private static Transform CreateBone(string name, Transform parent)
        {
            var bone = new GameObject(name).transform;
            bone.SetParent(parent, false);
            return bone;
        }
    }
}
