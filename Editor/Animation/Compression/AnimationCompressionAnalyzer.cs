using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation.Compression;
using UnityEditor;
using UnityEngine;

namespace HN.Framework.Editor.Animation.Compression
{
    /// <summary>
    /// 片段压缩质检报告（文档 18：量化 + 关键帧减少后的体积与误差）。
    /// </summary>
    public sealed class AnimationCompressionReport
    {
        /// <summary>通道（曲线）数量。</summary>
        public int CurveCount;

        /// <summary>重采样后的原始关键帧总数。</summary>
        public int RawKeyCount;

        /// <summary>关键帧减少后的总数。</summary>
        public int ReducedKeyCount;

        /// <summary>估算压缩后字节数（每关键帧 2 字节 + 每通道 12 字节头）。</summary>
        public int EstimatedBytes;

        /// <summary>最大重建误差（绝对值）。</summary>
        public double MaxError;

        /// <summary>平均重建误差。</summary>
        public double AverageError;

        /// <summary>压缩率（减少后 / 原始）。</summary>
        public double KeyRatio => RawKeyCount > 0 ? ReducedKeyCount / (double)RawKeyCount : 0d;
    }

    /// <summary>
    /// 动画片段的压缩质检：按固定采样率重采样曲线，套用逻辑层同一套关键帧减少算法，
    /// 统计压缩后体积与重建误差，用于上线前评估压缩参数。
    /// </summary>
    public static class AnimationCompressionAnalyzer
    {
        /// <summary>默认采样帧率。</summary>
        public const int DefaultSampleRate = 30;

        /// <summary>
        /// 分析片段（所有 float 曲线）。
        /// </summary>
        /// <param name="clip">目标片段。</param>
        /// <param name="settings">压缩设置（null 用默认）。</param>
        /// <param name="sampleRate">重采样帧率。</param>
        public static AnimationCompressionReport Analyze(AnimationClip clip, AnimationCompressionSettings settings = null,
            int sampleRate = DefaultSampleRate)
        {
            if (clip == null)
            {
                throw new ArgumentNullException(nameof(clip));
            }

            settings = settings ?? AnimationCompressionSettings.Default;
            var report = new AnimationCompressionReport();
            if (clip.length <= 0f)
            {
                return report;
            }

            int samples = Mathf.Max(2, Mathf.CeilToInt(clip.length * Mathf.Max(1, sampleRate)));
            var bindings = AnimationUtility.GetCurveBindings(clip);
            var rawKeys = new List<AnimationScalarKey>(samples);
            double errorSum = 0d;
            long errorCount = 0;

            for (int b = 0; b < bindings.Length; b++)
            {
                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, bindings[b]);
                if (curve == null || curve.length == 0)
                {
                    continue;
                }

                rawKeys.Clear();
                for (int i = 0; i < samples; i++)
                {
                    double time = clip.length * i / (double)(samples - 1);
                    rawKeys.Add(new AnimationScalarKey
                    {
                        Time = time,
                        Value = curve.Evaluate((float)time),
                    });
                }

                List<AnimationScalarKey> reduced = AnimationCompression.ReduceScalarKeys(rawKeys, settings.PositionTolerance);
                report.CurveCount++;
                report.RawKeyCount += rawKeys.Count;
                report.ReducedKeyCount += reduced.Count;
                report.EstimatedBytes += reduced.Count * 2 + 12;

                for (int i = 0; i < rawKeys.Count; i++)
                {
                    double reconstructed = Evaluate(reduced, rawKeys[i].Time);
                    double error = Math.Abs(reconstructed - rawKeys[i].Value);
                    if (error > report.MaxError)
                    {
                        report.MaxError = error;
                    }

                    errorSum += error;
                    errorCount++;
                }
            }

            report.AverageError = errorCount > 0 ? errorSum / errorCount : 0d;
            return report;
        }

        private static double Evaluate(List<AnimationScalarKey> keys, double time)
        {
            if (keys.Count == 0)
            {
                return 0d;
            }

            if (time <= keys[0].Time)
            {
                return keys[0].Value;
            }

            if (time >= keys[keys.Count - 1].Time)
            {
                return keys[keys.Count - 1].Value;
            }

            for (int i = 0; i < keys.Count - 1; i++)
            {
                AnimationScalarKey current = keys[i];
                AnimationScalarKey next = keys[i + 1];
                if (time < current.Time || time > next.Time)
                {
                    continue;
                }

                double span = next.Time - current.Time;
                if (span <= 0d)
                {
                    return current.Value;
                }

                double t = (time - current.Time) / span;
                return current.Value + (next.Value - current.Value) * t;
            }

            return keys[keys.Count - 1].Value;
        }
    }
}
