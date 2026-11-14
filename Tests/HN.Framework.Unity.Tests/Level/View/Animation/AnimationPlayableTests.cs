using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Unity.Level.View.Animation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Playables;

namespace HN.Framework.Unity.Tests.Level.View.Animation
{
    /// <summary>
    /// PlayableGraph 表现层（P1 图构建 / P2 混合 / P4 输出）测试。
    /// </summary>
    [TestFixture]
    public class AnimationPlayableTests
    {
        private GameObject _root;
        private AnimationClip _clip;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("PlayableTestRoot");
            _clip = new AnimationClip { name = "idle" };
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }

            if (_clip != null)
            {
                Object.DestroyImmediate(_clip);
            }
        }

        [Test]
        public void ApplySnapshot_BuildsGraphAndSetsWeights()
        {
            PlayableAnimationRepresentation representation = CreateRepresentation(out GameObject host);
            Assert.That(host, Is.Not.Null);

            representation.ApplySnapshot(CreateSnapshot("idle", 1f, 0.5d));

            Assert.That(representation.IsBuilt, Is.True);
            Assert.That(representation.InputCount, Is.EqualTo(1));
            Assert.That(representation.GetInputWeight(0), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(representation.Graph.IsValid(), Is.True);
        }

        [Test]
        public void ApplySnapshot_UnknownState_KeepsWeightsZero()
        {
            PlayableAnimationRepresentation representation = CreateRepresentation(out _);

            representation.ApplySnapshot(CreateSnapshot("missing", 1f, 0.25d));

            Assert.That(representation.IsBuilt, Is.True);
            Assert.That(representation.GetInputWeight(0), Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void SetLod_Culled_DoesNotThrow()
        {
            PlayableAnimationRepresentation representation = CreateRepresentation(out _);
            representation.ApplySnapshot(CreateSnapshot("idle", 1f, 0.5d));

            Assert.DoesNotThrow(() => representation.SetLod(AnimationLodLevel.Culled));
            Assert.DoesNotThrow(() => representation.ApplySnapshot(CreateSnapshot("idle", 1f, 0.75d)));
            Assert.DoesNotThrow(() => representation.SetLod(AnimationLodLevel.Full));
        }

        [Test]
        public void Rebuild_RecreatesValidGraph()
        {
            PlayableAnimationRepresentation representation = CreateRepresentation(out _);
            representation.ApplySnapshot(CreateSnapshot("idle", 1f, 0.5d));
            PlayableGraph first = representation.Graph;

            representation.Rebuild();

            Assert.That(representation.IsBuilt, Is.True);
            Assert.That(representation.Graph.IsValid(), Is.True);
            Assert.That(representation.Graph.Equals(first), Is.False);
        }

        private PlayableAnimationRepresentation CreateRepresentation(out GameObject host)
        {
            host = new GameObject("playable");
            host.transform.SetParent(_root.transform, false);
            host.AddComponent<Animator>();
            PlayableAnimationRepresentation representation = host.AddComponent<PlayableAnimationRepresentation>();
            representation.SetBindings(new[]
            {
                new PlayableAnimationRepresentation.ClipBinding { StateName = "idle", Clip = _clip },
            });
            return representation;
        }

        private static AnimationStateSnapshot CreateSnapshot(string stateName, float weight, double normalizedTime)
        {
            var snapshot = new AnimationStateSnapshot();
            snapshot.SetLayer(0, new AnimationLayerSnapshot
            {
                LayerIndex = 0,
                StateHash = AnimationHash.Compute(stateName),
                NormalizedTime = normalizedTime,
                Weight = weight,
                Loop = true,
            });
            return snapshot;
        }
    }
}
