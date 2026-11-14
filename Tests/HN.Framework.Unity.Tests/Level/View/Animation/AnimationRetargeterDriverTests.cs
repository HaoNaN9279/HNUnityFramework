using HN.Framework.Unity.Level.View.Animation.Rig;
using NUnit.Framework;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Level.View.Animation
{
    /// <summary>
    /// 运行时重定向驱动测试（文档 17）。
    /// </summary>
    [TestFixture]
    public class AnimationRetargeterDriverTests
    {
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("RetargetRoot");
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
        public void Apply_CopiesSourceRotationToTarget()
        {
            Transform source = CreateBone("source");
            Transform target = CreateBone("target");
            source.localRotation = Quaternion.Euler(0f, 90f, 0f);

            AnimationRetargeterDriver driver = _root.AddComponent<AnimationRetargeterDriver>();
            driver.SourceBones = new[] { source };
            driver.TargetBones = new[] { target };

            int applied = driver.Apply();

            Assert.That(applied, Is.EqualTo(1));
            Vector3 forward = target.localRotation * Vector3.forward;
            Assert.That(forward.x, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(forward.z, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void Apply_WithPoseOffset_CancelsReferenceRotation()
        {
            Transform source = CreateBone("source");
            Transform target = CreateBone("target");
            source.localRotation = Quaternion.Euler(0f, 90f, 0f);

            AnimationRetargeterDriver driver = _root.AddComponent<AnimationRetargeterDriver>();
            driver.SourceBones = new[] { source };
            driver.TargetBones = new[] { target };
            driver.SourcePose.SetRotation(0, new HN.Framework.Core.Level.Logic.Animation.Additive.AnimationQuaternion(0d,
                System.Math.Sin(System.Math.PI / 4d), 0d, System.Math.Cos(System.Math.PI / 4d)));

            driver.Apply();

            // 源参考已是 90°，源当前也是 90° → 差量为单位旋转
            Assert.That(Quaternion.Angle(Quaternion.identity, target.localRotation), Is.EqualTo(0f).Within(0.5f));
        }

        [Test]
        public void Apply_WithoutBones_DoesNothing()
        {
            AnimationRetargeterDriver driver = _root.AddComponent<AnimationRetargeterDriver>();

            Assert.That(driver.BoneCount, Is.EqualTo(0));
            Assert.DoesNotThrow(() => driver.Apply());
        }

        private Transform CreateBone(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            return go.transform;
        }
    }
}
