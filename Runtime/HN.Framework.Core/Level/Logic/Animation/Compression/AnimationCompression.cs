using System;
using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Compression
{
    /// <summary>
    /// 标量关键帧。
    /// </summary>
    public struct AnimationScalarKey
    {
        /// <summary>时间（秒）。</summary>
        public double Time;

        /// <summary>数值。</summary>
        public double Value;

        /// <summary>构造。</summary>
        public AnimationScalarKey(double time, double value)
        {
            Time = time;
            Value = value;
        }
    }

    /// <summary>
    /// 压缩参数：量化位宽 + 关键帧减少容差。
    /// </summary>
    public sealed class AnimationCompressionSettings
    {
        /// <summary>位置量化位宽（默认 16）。</summary>
        public int PositionBits = 16;

        /// <summary>旋转量化位宽（默认 16，smallest-three 共 48bit）。</summary>
        public int RotationBits = 16;

        /// <summary>缩放量化位宽（默认 16）。</summary>
        public int ScaleBits = 16;

        /// <summary>位置关键帧减少容差（相对误差，默认 0.001）。</summary>
        public double PositionTolerance = 0.001d;

        /// <summary>旋转关键帧减少容差（默认 0.001）。</summary>
        public double RotationTolerance = 0.001d;

        /// <summary>缩放关键帧减少容差（默认 0.001）。</summary>
        public double ScaleTolerance = 0.001d;

        /// <summary>默认参数。</summary>
        public static AnimationCompressionSettings Default => new AnimationCompressionSettings();
    }

    /// <summary>
    /// 动画压缩工具：四元数 smallest-three、向量/时间量化、关键帧减少。
    /// 加载时一次性解压，运行时不再解码。
    /// </summary>
    public static class AnimationCompression
    {
        private const double QuaternionComponentScale = 32767d / 0.7071067811865476d;

        /// <summary>
        /// 四元数压缩为 smallest-three：2bit 最大分量索引 + 3×16bit。
        /// </summary>
        public static void CompressQuaternion(
            double x,
            double y,
            double z,
            double w,
            out short a,
            out short b,
            out short c,
            out byte largest)
        {
            double ax = Math.Abs(x);
            double ay = Math.Abs(y);
            double az = Math.Abs(z);
            double aw = Math.Abs(w);

            largest = 0;
            double max = ax;
            if (ay > max)
            {
                max = ay;
                largest = 1;
            }

            if (az > max)
            {
                max = az;
                largest = 2;
            }

            if (aw > max)
            {
                largest = 3;
            }

            // 保证最大分量为正，其余三分量按顺序打包
            double sign = 1d;
            switch (largest)
            {
                case 0:
                    sign = x < 0d ? -1d : 1d;
                    a = Quantize(y * sign, QuaternionComponentScale);
                    b = Quantize(z * sign, QuaternionComponentScale);
                    c = Quantize(w * sign, QuaternionComponentScale);
                    break;
                case 1:
                    sign = y < 0d ? -1d : 1d;
                    a = Quantize(x * sign, QuaternionComponentScale);
                    b = Quantize(z * sign, QuaternionComponentScale);
                    c = Quantize(w * sign, QuaternionComponentScale);
                    break;
                case 2:
                    sign = z < 0d ? -1d : 1d;
                    a = Quantize(x * sign, QuaternionComponentScale);
                    b = Quantize(y * sign, QuaternionComponentScale);
                    c = Quantize(w * sign, QuaternionComponentScale);
                    break;
                default:
                    sign = w < 0d ? -1d : 1d;
                    a = Quantize(x * sign, QuaternionComponentScale);
                    b = Quantize(y * sign, QuaternionComponentScale);
                    c = Quantize(z * sign, QuaternionComponentScale);
                    break;
            }
        }

        /// <summary>
        /// 解压 smallest-three 四元数。
        /// </summary>
        public static void DecompressQuaternion(short a, short b, short c, byte largest, out double x, out double y, out double z, out double w)
        {
            double qa = a / QuaternionComponentScale;
            double qb = b / QuaternionComponentScale;
            double qc = c / QuaternionComponentScale;
            double sum = qa * qa + qb * qb + qc * qc;
            double qd = Math.Sqrt(Math.Max(0d, 1d - sum));

            switch (largest)
            {
                case 0:
                    x = qd;
                    y = qa;
                    z = qb;
                    w = qc;
                    break;
                case 1:
                    x = qa;
                    y = qd;
                    z = qb;
                    w = qc;
                    break;
                case 2:
                    x = qa;
                    y = qb;
                    z = qd;
                    w = qc;
                    break;
                default:
                    x = qa;
                    y = qb;
                    z = qc;
                    w = qd;
                    break;
            }
        }

        /// <summary>把 [min, min+range] 区间的值量化为有符号定长整数（<paramref name="bits"/> ≤ 16）。</summary>
        public static short QuantizeRange(double value, double min, double range, int bits = 16)
        {
            if (range <= 1e-12d)
            {
                return 0;
            }

            int safeBits = bits < 2 ? 2 : (bits > 16 ? 16 : bits);
            int levels = (1 << (safeBits - 1)) - 1;
            double normalized = (value - min) / range;
            if (normalized < 0d)
            {
                normalized = 0d;
            }
            else if (normalized > 1d)
            {
                normalized = 1d;
            }

            double scaled = Math.Round((normalized * 2d - 1d) * levels);
            if (scaled < -levels)
            {
                scaled = -levels;
            }
            else if (scaled > levels)
            {
                scaled = levels;
            }

            return (short)scaled;
        }

        /// <summary>从有符号定长量化值还原。</summary>
        public static double DequantizeRange(short quantized, double min, double range, int bits = 16)
        {
            int safeBits = bits < 2 ? 2 : (bits > 16 ? 16 : bits);
            int levels = (1 << (safeBits - 1)) - 1;
            double normalized = (quantized / (double)levels + 1d) * 0.5d;
            return min + normalized * range;
        }

        /// <summary>时间量化为 16bit 归一化值。</summary>
        public static ushort QuantizeTime(double time, double duration)
        {
            if (duration <= 1e-9d)
            {
                return 0;
            }

            double normalized = Math.Max(0d, Math.Min(1d, time / duration));
            return (ushort)Math.Round(normalized * 65535d);
        }

        /// <summary>时间反量化。</summary>
        public static double DequantizeTime(ushort quantized, double duration)
        {
            return quantized / 65535d * duration;
        }

        /// <summary>
        /// 关键帧减少：迭代移除可被线性插值近似替代的关键帧。
        /// 判定条件 <c>|Original − Reduced| / max(|Original|, eps) &gt; tolerance</c> 时保留。
        /// </summary>
        /// <param name="keys">输入关键帧（按时间升序）。</param>
        /// <param name="tolerance">相对误差容差。</param>
        /// <returns>减少后的关键帧列表（首尾必保留）。</returns>
        public static List<AnimationScalarKey> ReduceScalarKeys(IReadOnlyList<AnimationScalarKey> keys, double tolerance)
        {
            var result = new List<AnimationScalarKey>(keys.Count);
            if (keys.Count <= 2)
            {
                for (int i = 0; i < keys.Count; i++)
                {
                    result.Add(keys[i]);
                }

                return result;
            }

            // 反复扫描直到一轮内没有关键帧被移除：从尾部向前删，避免索引失效。
            var reduced = new List<AnimationScalarKey>(keys);
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < 64)
            {
                changed = false;
                for (int i = reduced.Count - 2; i >= 1; i--)
                {
                    if (!TryRemove(reduced, i, tolerance))
                    {
                        continue;
                    }

                    reduced.RemoveAt(i);
                    changed = true;
                }
            }

            result.AddRange(reduced);
            return result;
        }

        private static bool TryRemove(List<AnimationScalarKey> keys, int index, double tolerance)
        {
            AnimationScalarKey prev = keys[index - 1];
            AnimationScalarKey next = keys[index + 1];
            AnimationScalarKey current = keys[index];

            double span = next.Time - prev.Time;
            if (span <= 1e-9d)
            {
                return false;
            }

            double t = (current.Time - prev.Time) / span;
            double interpolated = prev.Value + (next.Value - prev.Value) * t;
            double scale = Math.Max(Math.Abs(current.Value), 1e-6d);

            return Math.Abs(current.Value - interpolated) / scale <= tolerance;
        }

        private static short Quantize(double value, double scale)
        {
            double scaled = Math.Round(value * scale);
            scaled = Math.Max(short.MinValue, Math.Min(short.MaxValue, scaled));
            return (short)scaled;
        }
    }
}
