using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.Compression;
using NUnit.Framework;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// 压缩片段二进制序列化测试（文档 18）。
    /// </summary>
    [TestFixture]
    public class AnimationCompressedClipSerializerTests
    {
        private static AnimationCompressedClip BuildClip()
        {
            var clip = new AnimationCompressedClip
            {
                Hash = AnimationHash.Compute("run"),
                Name = "run",
                Duration = 1d,
                Loop = true,
            };

            var keys = new List<AnimationRawKey>
            {
                new AnimationRawKey
                {
                    Time = 0d,
                    Rotation = AnimationQuaternion.Identity,
                    Position = new AnimationVector(0d, 0d, 0d),
                    Scale = AnimationVector.One,
                },
                new AnimationRawKey
                {
                    Time = 1d,
                    Rotation = AnimationQuaternion.AngleAxis(System.Math.PI, new AnimationVector(0d, 1d, 0d)),
                    Position = new AnimationVector(1d, 0d, 0d),
                    Scale = new AnimationVector(2d, 2d, 2d),
                },
            };

            clip.AddTrack(AnimationCompressedBoneTrack.Build(0, keys, null, true, true));
            return clip;
        }

        [Test]
        public void WriteRead_PreservesMetadata()
        {
            AnimationCompressedClip source = BuildClip();

            AnimationCompressedClip restored = AnimationCompressedClipSerializer.Read(
                AnimationCompressedClipSerializer.Write(source));

            Assert.That(restored, Is.Not.Null);
            Assert.That(restored.Hash, Is.EqualTo(source.Hash));
            Assert.That(restored.Duration, Is.EqualTo(1d).Within(1e-9));
            Assert.That(restored.Loop, Is.True);
            Assert.That(restored.TrackCount, Is.EqualTo(1));
        }

        [Test]
        public void WriteRead_PreservesSampledPose()
        {
            AnimationCompressedClip source = BuildClip();
            AnimationCompressedClip restored = AnimationCompressedClipSerializer.Read(
                AnimationCompressedClipSerializer.Write(source));

            source.Sample(0, 0.5d, out AnimationQuaternion sourceRotation,
                out AnimationVector sourcePosition, out AnimationVector sourceScale);
            restored.Sample(0, 0.5d, out AnimationQuaternion restoredRotation,
                out AnimationVector restoredPosition, out AnimationVector restoredScale);

            Assert.That(restoredRotation.W, Is.EqualTo(sourceRotation.W).Within(1e-4));
            Assert.That(restoredRotation.Y, Is.EqualTo(sourceRotation.Y).Within(1e-4));
            Assert.That(restoredPosition.X, Is.EqualTo(sourcePosition.X).Within(1e-3));
            Assert.That(restoredScale.X, Is.EqualTo(sourceScale.X).Within(1e-3));
        }

        [Test]
        public void Read_EmptyPayload_ReturnsNull()
        {
            Assert.That(AnimationCompressedClipSerializer.Read(null), Is.Null);
            Assert.That(AnimationCompressedClipSerializer.Read(new byte[0]), Is.Null);
        }

        [Test]
        public void Read_BadMagic_ReturnsNull()
        {
            var payload = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 };

            Assert.That(AnimationCompressedClipSerializer.Read(payload), Is.Null);
        }

        [Test]
        public void Write_NullClip_ReturnsEmpty()
        {
            Assert.That(AnimationCompressedClipSerializer.Write(null).Length, Is.EqualTo(0));
        }
    }
}
