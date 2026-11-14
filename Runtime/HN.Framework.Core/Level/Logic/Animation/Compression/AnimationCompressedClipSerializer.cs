using System;
using System.IO;

namespace HN.Framework.Core.Level.Logic.Animation.Compression
{
    /// <summary>
    /// 压缩片段的二进制序列化（文档 18：离线压缩，加载时一次性解压）。
    /// </summary>
    public static class AnimationCompressedClipSerializer
    {
        private const uint Magic = 0x484E4131u; // "HNA1"

        /// <summary>序列化为字节数组。</summary>
        public static byte[] Write(AnimationCompressedClip clip)
        {
            if (clip == null)
            {
                return Array.Empty<byte>();
            }

            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Magic);
                writer.Write(clip.Hash);
                writer.Write(clip.Duration);
                writer.Write(clip.Loop);
                writer.Write(clip.TrackCount);

                for (int t = 0; t < clip.TrackCount; t++)
                {
                    AnimationCompressedBoneTrack track = clip.Tracks[t];
                    writer.Write(track.BoneIndex);
                    writer.Write(track.PositionBits);
                    writer.Write(track.ScaleBits);

                    WriteVector(writer, track.PositionMin);
                    WriteVector(writer, track.PositionRange);
                    WriteVector(writer, track.ScaleMin);
                    WriteVector(writer, track.ScaleRange);

                    writer.Write(track.Keys.Length);
                    for (int k = 0; k < track.Keys.Length; k++)
                    {
                        AnimationCompressedKey key = track.Keys[k];
                        writer.Write(key.Time);
                        writer.Write(key.RotationA);
                        writer.Write(key.RotationB);
                        writer.Write(key.RotationC);
                        writer.Write(key.RotationLargest);
                        writer.Write(key.PositionX);
                        writer.Write(key.PositionY);
                        writer.Write(key.PositionZ);
                        writer.Write(key.ScaleX);
                        writer.Write(key.ScaleY);
                        writer.Write(key.ScaleZ);
                        writer.Write(key.HasPosition);
                        writer.Write(key.HasScale);
                    }
                }

                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>从字节数组还原；数据非法时返回 null。</summary>
        public static AnimationCompressedClip Read(byte[] payload)
        {
            if (payload == null || payload.Length < 12)
            {
                return null;
            }

            using (var stream = new MemoryStream(payload))
            using (var reader = new BinaryReader(stream))
            {
                if (reader.ReadUInt32() != Magic)
                {
                    return null;
                }

                var clip = new AnimationCompressedClip
                {
                    Hash = reader.ReadInt32(),
                    Duration = reader.ReadDouble(),
                    Loop = reader.ReadBoolean(),
                };

                int trackCount = reader.ReadInt32();
                if (trackCount < 0 || trackCount > 4096)
                {
                    return null;
                }

                for (int t = 0; t < trackCount; t++)
                {
                    int boneIndex = reader.ReadInt32();
                    int positionBits = reader.ReadInt32();
                    int scaleBits = reader.ReadInt32();

                    var track = new AnimationCompressedBoneTrack
                    {
                        BoneIndex = boneIndex,
                        PositionBits = positionBits,
                        ScaleBits = scaleBits,
                        PositionMin = ReadVector(reader),
                        PositionRange = ReadVector(reader),
                        ScaleMin = ReadVector(reader),
                        ScaleRange = ReadVector(reader),
                    };

                    int keyCount = reader.ReadInt32();
                    if (keyCount < 0)
                    {
                        return null;
                    }

                    var keys = new AnimationCompressedKey[keyCount];
                    for (int k = 0; k < keyCount; k++)
                    {
                        keys[k] = new AnimationCompressedKey
                        {
                            Time = reader.ReadUInt16(),
                            RotationA = reader.ReadInt16(),
                            RotationB = reader.ReadInt16(),
                            RotationC = reader.ReadInt16(),
                            RotationLargest = reader.ReadByte(),
                            PositionX = reader.ReadInt16(),
                            PositionY = reader.ReadInt16(),
                            PositionZ = reader.ReadInt16(),
                            ScaleX = reader.ReadInt16(),
                            ScaleY = reader.ReadInt16(),
                            ScaleZ = reader.ReadInt16(),
                            HasPosition = reader.ReadBoolean(),
                            HasScale = reader.ReadBoolean(),
                        };
                    }

                    track.Keys = keys;
                    clip.AddTrack(track);
                    if (clip.GetTrack(boneIndex) == null)
                    {
                        return null;
                    }
                }

                return clip;
            }
        }

        private static void WriteVector(BinaryWriter writer, in AnimationVector value)
        {
            writer.Write(value.X);
            writer.Write(value.Y);
            writer.Write(value.Z);
        }

        private static AnimationVector ReadVector(BinaryReader reader)
        {
            double x = reader.ReadDouble();
            double y = reader.ReadDouble();
            double z = reader.ReadDouble();
            return new AnimationVector(x, y, z);
        }
    }
}
