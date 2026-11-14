using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Warping;
using HN.Framework.Unity.Level.View.Animation.Warping;
using NUnit.Framework;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Level.View.Animation
{
    /// <summary>
    /// 运动扭曲目标提供者测试（文档 14）。
    /// </summary>
    [TestFixture]
    public class AnimationWarpTargetProviderTests
    {
        private GameObject _root;
        private GameObject _anchor;
        private AnimationWarpTargetProvider _provider;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("provider");
            _anchor = new GameObject("anchor");
            _anchor.transform.position = new Vector3(1f, 0f, 2f);
            _provider = _root.AddComponent<AnimationWarpTargetProvider>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }

            if (_anchor != null)
            {
                Object.DestroyImmediate(_anchor);
            }
        }

        [Test]
        public void TryGetWarpTarget_UnknownHash_ReturnsFalse()
        {
            Assert.That(_provider.TryGetWarpTarget(12345, out _), Is.False);
        }

        [Test]
        public void SetTarget_RegistersAnchorPosition()
        {
            _provider.SetTarget("Door", _anchor.transform);

            Assert.That(_provider.TargetCount, Is.EqualTo(1));
            Assert.That(_provider.TryGetWarpTarget(AnimationWarpTargetProvider.HashOf("Door"),
                out AnimationWarpTarget target), Is.True);
            Assert.That(target.Position.X, Is.EqualTo(1d).Within(1e-4));
            Assert.That(target.Position.Y, Is.EqualTo(0d).Within(1e-4));
            Assert.That(target.Position.Z, Is.EqualTo(2d).Within(1e-4));
        }

        [Test]
        public void TryGetWarpTarget_ReadsFacingFromForward()
        {
            _anchor.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            _provider.SetTarget("Door", _anchor.transform);

            _provider.TryGetWarpTarget(AnimationWarpTargetProvider.HashOf("Door"), out AnimationWarpTarget target);

            Assert.That(target.Facing, Is.EqualTo(90d).Within(0.5d));
        }

        [Test]
        public void SetTarget_WithIndex_ReplacesEntry()
        {
            _provider.SetTarget("Door", _anchor.transform);
            _provider.SetTarget("Window", _anchor.transform, 0);

            Assert.That(_provider.TargetCount, Is.EqualTo(1));
            Assert.That(_provider.TryGetWarpTarget(AnimationWarpTargetProvider.HashOf("Window"), out _), Is.True);
            Assert.That(_provider.TryGetWarpTarget(AnimationWarpTargetProvider.HashOf("Door"), out _), Is.False);
        }

        [Test]
        public void TryGetWarpTarget_NullAnchor_ReturnsFalse()
        {
            _provider.SetTarget("Ghost", null);

            Assert.That(_provider.TryGetWarpTarget(AnimationWarpTargetProvider.HashOf("Ghost"), out _), Is.False);
        }
    }
}
