using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Facial
{
    /// <summary>
    /// 基于能量与过零率的轻量口型分析器（文档 24：<see cref="ILipSyncAnalyzer"/> 的默认实现）。
    /// </summary>
    /// <remarks>
    /// 不依赖第三方语音识别：按固定窗口（默认 20ms）计算 RMS 能量与过零率，
    /// 静音 → <see cref="Viseme.Sil"/>，低过零率（开口音）→ <see cref="Viseme.Aa"/>，
    /// 中等过零率 → <see cref="Viseme.Oh"/>，高过零率（齿音/前元音）→ <see cref="Viseme.Ee"/>。
    /// 输出事件时间以窗口起点为准，权重为归一化能量。
    /// </remarks>
    public sealed class EnergyLipSyncAnalyzer : ILipSyncAnalyzer
    {
        /// <summary>默认窗口时长（秒）。</summary>
        public const double DefaultWindowSeconds = 0.02d;

        /// <summary>静音判定阈值（RMS，归一化到 [-1,1] 采样）。</summary>
        public double SilenceThreshold { get; set; } = 0.02d;

        /// <summary>开口音过零率上界。</summary>
        public double OpenZeroCrossingRate { get; set; } = 0.1d;

        /// <summary>齿音过零率下界。</summary>
        public double ClosedZeroCrossingRate { get; set; } = 0.3d;

        /// <summary>能量归一化上限，超过该值按 1 计算。</summary>
        public double EnergyScale { get; set; } = 0.5d;

        /// <summary>窗口时长（秒）。</summary>
        public double WindowSeconds { get; set; } = DefaultWindowSeconds;

        /// <inheritdoc />
        public void Analyze(double[] samples, int sampleRate, List<VisemeEvent> events)
        {
            if (samples == null || events == null || sampleRate <= 0 || samples.Length == 0)
            {
                return;
            }

            int window = (int)System.Math.Max(1d, System.Math.Round(WindowSeconds * sampleRate));
            for (int start = 0; start + 1 < samples.Length; start += window)
            {
                int end = System.Math.Min(start + window, samples.Length);
                int count = end - start;
                if (count < 2)
                {
                    break;
                }

                double sumSquares = 0d;
                int crossings = 0;
                for (int i = start; i < end; i++)
                {
                    double value = samples[i];
                    sumSquares += value * value;

                    if (i > start)
                    {
                        double previous = samples[i - 1];
                        if ((previous <= 0d && value > 0d) || (previous >= 0d && value < 0d))
                        {
                            crossings++;
                        }
                    }
                }

                double rms = System.Math.Sqrt(sumSquares / count);
                if (rms < SilenceThreshold)
                {
                    continue;
                }

                double zeroCrossingRate = crossings / (double)(count - 1);
                Viseme viseme = ResolveViseme(zeroCrossingRate);
                double weight = System.Math.Min(1d, rms / EnergyScale);
                events.Add(new VisemeEvent
                {
                    Time = start / (double)sampleRate,
                    Viseme = viseme,
                    Weight = weight,
                });
            }
        }

        private Viseme ResolveViseme(double zeroCrossingRate)
        {
            if (zeroCrossingRate < OpenZeroCrossingRate)
            {
                return Viseme.Aa;
            }

            return zeroCrossingRate < ClosedZeroCrossingRate ? Viseme.Oh : Viseme.Ee;
        }
    }
}
