using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation.Additive;

namespace HN.Framework.Core.Level.Logic.Animation.Compression
{
    /// <summary>
    /// 压缩后的骨骼关键帧。旋转用 smallest-three（32 bit），位置/缩放按量化范围定点存储。
    /// </summary>
    public struct AnimationCompressedKey
    {
        /// <summary>归一化时间量化值（0–65535）。</summary>
        public ushort Time;

        /// <summary>旋转分量 A。</summary>
        public short RotationA;

        /// <summary>旋转分量 B。</summary>
        public short RotationB;

        /// <summary>旋转分量 C。</summary>
        public short RotationC;

        /// <summary>旋转最大分量索引（0–3）。</summary>
        public byte RotationLargest;

        /// <summary>位置 X 量化值。</summary>
        public short PositionX;

        /// <summary>位置 Y 量化值。</summary>
        public short PositionY;

        /// <summary>位置 Z 量化值。</summary>
        public short PositionZ;

        /// <summary>缩放 X 量化值。</summary>
        public short ScaleX;

        /// <summary>缩放 Y 量化值。</summary>
        public short ScaleY;

        /// <summary>缩放 Z 量化值。</summary>
        public short ScaleZ;

        /// <summary>是否包含位置通道。</summary>
        public bool HasPosition;

        /// <summary>是否包含缩放通道。</summary>
        public bool HasScale;
    }

    /// <summary>
    /// 未压缩的采样关键帧（压缩输入 / 导出用）。
    /// </summary>
    public struct AnimationRawKey
    {
        /// <summary>归一化时间 [0,1]。</summary>
        public double Time;

        /// <summary>旋转。</summary>
        public AnimationQuaternion Rotation;

        /// <summary>位置。</summary>
        public AnimationVector Position;

        /// <summary>缩放。</summary>
        public AnimationVector Scale;
    }

    /// <summary>
    /// 单骨骼压缩轨道。
    /// </summary>
    public sealed class AnimationCompressedBoneTrack
    {
        /// <summary>骨骼索引。</summary>
        public int BoneIndex;

        /// <summary>压缩关键帧（时间升序）。</summary>
        public AnimationCompressedKey[] Keys = Array.Empty<AnimationCompressedKey>();

        /// <summary>位置量化下限。</summary>
        public AnimationVector PositionMin;

        /// <summary>位置量化范围。</summary>
        public AnimationVector PositionRange = AnimationVector.One;

        /// <summary>缩放量化下限。</summary>
        public AnimationVector ScaleMin = AnimationVector.One;

        /// <summary>缩放量化范围。</summary>
        public AnimationVector ScaleRange = AnimationVector.One;

        /// <summary>位置量化位数。</summary>
        public int PositionBits = 16;

        /// <summary>缩放量化位数。</summary>
        public int ScaleBits = 16;

        /// <summary>关键帧数量。</summary>
        public int KeyCount
        {
            get { return Keys.Length; }
        }

        /// <summary>
        /// 采样该骨骼姿态（时间之间线性插值，旋转用 slerp）。
        /// </summary>
        public bool Sample(double normalizedTime, out AnimationQuaternion rotation, out AnimationVector position, out AnimationVector scale)
        {
            rotation = AnimationQuaternion.Identity;
            position = AnimationVector.Zero;
            scale = AnimationVector.One;

            if (Keys.Length == 0)
            {
                return false;
            }

            double phase = normalizedTime;
            if (phase < 0d)
            {
                phase = 0d;
            }
            else if (phase > 1d)
            {
                phase = 1d;
            }

            ushort target = AnimationCompression.QuantizeTime(phase, 1d);
            int index = 0;
            while (index + 1 < Keys.Length && Keys[index + 1].Time <= target)
            {
                index++;
            }

            AnimationCompressedKey from = Keys[index];
            AnimationCompressedKey to = Keys[Math.Min(index + 1, Keys.Length - 1)];

            double fromTime = AnimationCompression.DequantizeTime(from.Time, 1d);
            double toTime = AnimationCompression.DequantizeTime(to.Time, 1d);
            double span = toTime - fromTime;
            double t = span <= 1e-9d ? 0d : (phase - fromTime) / span;
            if (t < 0d)
            {
                t = 0d;
            }
            else if (t > 1d)
            {
                t = 1d;
            }

            DecompressRotation(from, out AnimationQuaternion fromRotation);
            DecompressRotation(to, out AnimationQuaternion toRotation);
            rotation = AnimationQuaternion.Slerp(fromRotation, toRotation, t);

            if (from.HasPosition && to.HasPosition)
            {
                position = AnimationVector.Lerp(DecompressPosition(from), DecompressPosition(to), t);
            }

            if (from.HasScale && to.HasScale)
            {
                scale = AnimationVector.Lerp(DecompressScale(from), DecompressScale(to), t);
            }

            return true;
        }

        /// <summary>
        /// 由原始关键帧构建轨道。
        /// </summary>
        public static AnimationCompressedBoneTrack Build(
            int boneIndex,
            IReadOnlyList<AnimationRawKey> rawKeys,
            AnimationCompressionSettings settings = null,
            bool includePosition = true,
            bool includeScale = false)
        {
            var track = new AnimationCompressedBoneTrack { BoneIndex = boneIndex };
            if (rawKeys == null || rawKeys.Count == 0)
            {
                return track;
            }

            AnimationCompressionSettings effective = settings ?? new AnimationCompressionSettings();
            track.PositionBits = effective.PositionBits;
            track.ScaleBits = effective.ScaleBits;

            AnimationVector positionMin = new AnimationVector(double.MaxValue, double.MaxValue, double.MaxValue);
            AnimationVector positionMax = new AnimationVector(double.MinValue, double.MinValue, double.MinValue);
            AnimationVector scaleMin = new AnimationVector(double.MaxValue, double.MaxValue, double.MaxValue);
            AnimationVector scaleMax = new AnimationVector(double.MinValue, double.MinValue, double.MinValue);

            for (int i = 0; i < rawKeys.Count; i++)
            {
                AnimationRawKey key = rawKeys[i];
                positionMin = new AnimationVector(
                    Math.Min(positionMin.X, key.Position.X), Math.Min(positionMin.Y, key.Position.Y), Math.Min(positionMin.Z, key.Position.Z));
                positionMax = new AnimationVector(
                    Math.Max(positionMax.X, key.Position.X), Math.Max(positionMax.Y, key.Position.Y), Math.Max(positionMax.Z, key.Position.Z));
                scaleMin = new AnimationVector(
                    Math.Min(scaleMin.X, key.Scale.X), Math.Min(scaleMin.Y, key.Scale.Y), Math.Min(scaleMin.Z, key.Scale.Z));
                scaleMax = new AnimationVector(
                    Math.Max(scaleMax.X, key.Scale.X), Math.Max(scaleMax.Y, key.Scale.Y), Math.Max(scaleMax.Z, key.Scale.Z));
            }

            track.PositionMin = positionMin;
            track.PositionRange = positionMax - positionMin;
            track.ScaleMin = scaleMin;
            track.ScaleRange = scaleMax - scaleMin;

            var keys = new AnimationCompressedKey[rawKeys.Count];
            for (int i = 0; i < rawKeys.Count; i++)
            {
                AnimationRawKey raw = rawKeys[i];
                AnimationCompression.CompressQuaternion(
                    raw.Rotation.X, raw.Rotation.Y, raw.Rotation.Z, raw.Rotation.W,
                    out short a, out short b, out short c, out byte largest);

                keys[i] = new AnimationCompressedKey
                {
                    Time = AnimationCompression.QuantizeTime(raw.Time, 1d),
                    RotationA = a,
                    RotationB = b,
                    RotationC = c,
                    RotationLargest = largest,
                    HasPosition = includePosition,
                    HasScale = includeScale,
                };

                if (includePosition)
                {
                    keys[i].PositionX = AnimationCompression.QuantizeRange(raw.Position.X, track.PositionMin.X, track.PositionRange.X, track.PositionBits);
                    keys[i].PositionY = AnimationCompression.QuantizeRange(raw.Position.Y, track.PositionMin.Y, track.PositionRange.Y, track.PositionBits);
                    keys[i].PositionZ = AnimationCompression.QuantizeRange(raw.Position.Z, track.PositionMin.Z, track.PositionRange.Z, track.PositionBits);
                }

                if (includeScale)
                {
                    keys[i].ScaleX = AnimationCompression.QuantizeRange(raw.Scale.X, track.ScaleMin.X, track.ScaleRange.X, track.ScaleBits);
                    keys[i].ScaleY = AnimationCompression.QuantizeRange(raw.Scale.Y, track.ScaleMin.Y, track.ScaleRange.Y, track.ScaleBits);
                    keys[i].ScaleZ = AnimationCompression.QuantizeRange(raw.Scale.Z, track.ScaleMin.Z, track.ScaleRange.Z, track.ScaleBits);
                }
            }

            track.Keys = keys;
            return track;
        }

        private void DecompressRotation(in AnimationCompressedKey key, out AnimationQuaternion rotation)
        {
            AnimationCompression.DecompressQuaternion(
                key.RotationA, key.RotationB, key.RotationC, key.RotationLargest,
                out double x, out double y, out double z, out double w);
            rotation = new AnimationQuaternion(x, y, z, w).Normalized;
        }

        private AnimationVector DecompressPosition(in AnimationCompressedKey key)
        {
            return new AnimationVector(
                AnimationCompression.DequantizeRange(key.PositionX, PositionMin.X, PositionRange.X, PositionBits),
                AnimationCompression.DequantizeRange(key.PositionY, PositionMin.Y, PositionRange.Y, PositionBits),
                AnimationCompression.DequantizeRange(key.PositionZ, PositionMin.Z, PositionRange.Z, PositionBits));
        }

        private AnimationVector DecompressScale(in AnimationCompressedKey key)
        {
            return new AnimationVector(
                AnimationCompression.DequantizeRange(key.ScaleX, ScaleMin.X, ScaleRange.X, ScaleBits),
                AnimationCompression.DequantizeRange(key.ScaleY, ScaleMin.Y, ScaleRange.Y, ScaleBits),
                AnimationCompression.DequantizeRange(key.ScaleZ, ScaleMin.Z, ScaleRange.Z, ScaleBits));
        }
    }

    /// <summary>
    /// 压缩片段：一组骨骼轨道，加载时一次性解压，采样时按归一化时间插值。
    /// </summary>
    public sealed class AnimationCompressedClip
    {
        /// <summary>片段哈希。</summary>
        public int Hash;

        /// <summary>名称。</summary>
        public string Name;

        /// <summary>时长（秒）。</summary>
        public double Duration = 1d;

        /// <summary>是否循环。</summary>
        public bool Loop = true;

        /// <summary>轨道集合。</summary>
        public readonly List<AnimationCompressedBoneTrack> Tracks = new List<AnimationCompressedBoneTrack>();

        /// <summary>轨道数量。</summary>
        public int TrackCount
        {
            get { return Tracks.Count; }
        }

        /// <summary>添加轨道。</summary>
        public void AddTrack(AnimationCompressedBoneTrack track)
        {
            if (track != null)
            {
                Tracks.Add(track);
            }
        }

        /// <summary>按骨骼索引查找轨道。</summary>
        public AnimationCompressedBoneTrack GetTrack(int boneIndex)
        {
            for (int i = 0; i < Tracks.Count; i++)
            {
                if (Tracks[i].BoneIndex == boneIndex)
                {
                    return Tracks[i];
                }
            }

            return null;
        }

        /// <summary>
        /// 采样指定骨骼。
        /// </summary>
        public bool Sample(int boneIndex, double normalizedTime, out AnimationQuaternion rotation, out AnimationVector position, out AnimationVector scale)
        {
            rotation = AnimationQuaternion.Identity;
            position = AnimationVector.Zero;
            scale = AnimationVector.One;

            AnimationCompressedBoneTrack track = GetTrack(boneIndex);
            if (track == null)
            {
                return false;
            }

            double phase = normalizedTime;
            if (Loop)
            {
                phase -= Math.Floor(phase);
            }

            return track.Sample(phase, out rotation, out position, out scale);
        }

        /// <summary>
        /// 采样全部轨道到结果数组（按轨道顺序）。
        /// </summary>
        public void SampleAll(double normalizedTime, AnimationQuaternion[] rotations, AnimationVector[] positions = null, AnimationVector[] scales = null)
        {
            for (int i = 0; i < Tracks.Count; i++)
            {
                Tracks[i].Sample(normalizedTime, out AnimationQuaternion rotation, out AnimationVector position, out AnimationVector scale);
                if (rotations != null && i < rotations.Length)
                {
                    rotations[i] = rotation;
                }

                if (positions != null && i < positions.Length)
                {
                    positions[i] = position;
                }

                if (scales != null && i < scales.Length)
                {
                    scales[i] = scale;
                }
            }
        }
    }
}
