using System.Collections.Generic;
using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.Compression;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// 压缩片段构建与采样测试（文档 18）。
    /// </summary>
    [TestFixture]
    public class AnimationCompressionTests
    {
        private static List<AnimationRawKey> CreateKeys(int count)
        {
            var keys = new List<AnimationRawKey>(count);
            for (int i = 0; i < count; i++)
            {
                double t = count <= 1 ? 0d : (double)i / (count - 1);
                keys.Add(new AnimationRawKey
                {
                    Time = t,
                    Rotation = AnimationQuaternion.AngleAxis(t * System.Math.PI * 0.5d, AnimationVector.Up),
                    Position = new AnimationVector(0d, t * 2d, 0d),
                    Scale = new AnimationVector(1d, 1d, 1d),
                });
            }

            return keys;
        }

        [Test]
        public void Build_KeepsAllKeys()
        {
            AnimationCompressedBoneTrack track = AnimationCompressedBoneTrack.Build(3, CreateKeys(5));

            Assert.That(track.BoneIndex, Is.EqualTo(3));
            Assert.That(track.KeyCount, Is.EqualTo(5));
        }

        [Test]
        public void Sample_AtKeyTime_ReturnsOriginalRotation()
        {
            AnimationCompressedBoneTrack track = AnimationCompressedBoneTrack.Build(0, CreateKeys(3));

            track.Sample(0.5d, out AnimationQuaternion rotation, out _, out _);
            AnimationQuaternion expected = AnimationQuaternion.AngleAxis(System.Math.PI * 0.25d, AnimationVector.Up);

            Assert.That(rotation.X, Is.EqualTo(expected.X).Within(1e-3d));
            Assert.That(rotation.W, Is.EqualTo(expected.W).Within(1e-3d));
        }

        [Test]
        public void Sample_BetweenKeys_InterpolatesPosition()
        {
            AnimationCompressedBoneTrack track = AnimationCompressedBoneTrack.Build(0, CreateKeys(3));

            track.Sample(0.25d, out _, out AnimationVector position, out _);

            Assert.That(position.Y, Is.EqualTo(0.5d).Within(0.02d));
        }

        [Test]
        public void Sample_WithoutPositionChannel_KeepsZero()
        {
            AnimationCompressedBoneTrack track = AnimationCompressedBoneTrack.Build(0, CreateKeys(3), includePosition: false);

            track.Sample(0.5d, out _, out AnimationVector position, out _);

            Assert.That(position.Y, Is.EqualTo(0d));
        }

        [Test]
        public void Sample_ScaleChannel_RoundTrips()
        {
            var keys = CreateKeys(2);
            for (int i = 0; i < keys.Count; i++)
            {
                AnimationRawKey key = keys[i];
                key.Scale = new AnimationVector(1d + i, 2d, 0.5d);
                keys[i] = key;
            }

            AnimationCompressedBoneTrack track = AnimationCompressedBoneTrack.Build(0, keys, includeScale: true);
            track.Sample(0.5d, out _, out _, out AnimationVector scale);

            Assert.That(scale.X, Is.EqualTo(1.5d).Within(0.01d));
            Assert.That(scale.Y, Is.EqualTo(2d).Within(0.01d));
        }

        [Test]
        public void Clip_Sample_LoopsNormalizedTime()
        {
            var clip = new AnimationCompressedClip { Hash = 1, Duration = 1d, Loop = true };
            clip.AddTrack(AnimationCompressedBoneTrack.Build(0, CreateKeys(3)));

            bool ok = clip.Sample(0, 1.5d, out _, out AnimationVector position, out _);

            Assert.That(ok, Is.True);
            Assert.That(position.Y, Is.EqualTo(1d).Within(0.05d));
        }

        [Test]
        public void Clip_GetTrack_MissingBone_ReturnsNull()
        {
            var clip = new AnimationCompressedClip();
            clip.AddTrack(AnimationCompressedBoneTrack.Build(0, CreateKeys(2)));

            Assert.That(clip.GetTrack(7), Is.Null);
            Assert.That(clip.Sample(7, 0d, out _, out _, out _), Is.False);
        }

        [Test]
        public void Clip_SampleAll_FillsRotationBuffer()
        {
            var clip = new AnimationCompressedClip();
            clip.AddTrack(AnimationCompressedBoneTrack.Build(0, CreateKeys(3)));
            clip.AddTrack(AnimationCompressedBoneTrack.Build(1, CreateKeys(3)));
            var rotations = new AnimationQuaternion[2];

            clip.SampleAll(0d, rotations);

            Assert.That(rotations[0].W, Is.EqualTo(1d).Within(1e-2d));
            Assert.That(rotations[1].W, Is.EqualTo(1d).Within(1e-2d));
        }

        [Test]
        public void EmptyTrack_Sample_ReturnsFalse()
        {
            var track = AnimationCompressedBoneTrack.Build(0, new List<AnimationRawKey>());

            Assert.That(track.Sample(0.5d, out _, out _, out _), Is.False);
        }
    }
}
