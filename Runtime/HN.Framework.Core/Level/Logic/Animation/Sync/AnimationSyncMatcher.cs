using System;

namespace HN.Framework.Core.Level.Logic.Animation.Sync
{
    /// <summary>
    /// 同步组相位匹配器：把源状态的归一化时间映射到目标状态的归一化时间，
    /// 使用同语义同步标记区间做局部比例插值，保证落脚点/转身节奏对齐。
    /// </summary>
    public static class AnimationSyncMatcher
    {
        /// <summary>
        /// 计算目标状态的归一化时间。
        /// </summary>
        /// <param name="sourcePhase">源状态当前归一化时间 [0,1)。</param>
        /// <param name="source">源片段信息。</param>
        /// <param name="target">目标片段信息。</param>
        /// <param name="semantic">用于对齐的语义标记。</param>
        /// <param name="mode">匹配模式。</param>
        /// <param name="deltaTime">本帧时间增量（秒），用于预测式外推。</param>
        /// <param name="speed">源状态播放速度。</param>
        /// <returns>目标状态的归一化时间 [0,1)。</returns>
        public static double MatchPhase(
            double sourcePhase,
            AnimationSyncClipEntry source,
            AnimationSyncClipEntry target,
            AnimationSyncSemantic semantic,
            AnimationSyncMatchMode mode,
            double deltaTime,
            double speed = 1d)
        {
            if (source == null || target == null)
            {
                return Clamp01(sourcePhase);
            }

            double phase = Wrap01(sourcePhase);

            if (mode == AnimationSyncMatchMode.Direct)
            {
                return phase;
            }

            // 预测式：先用当前速率外推到本帧末的相位，避免切换瞬间落后一帧
            if (mode == AnimationSyncMatchMode.Predictive || mode == AnimationSyncMatchMode.FootPlant)
            {
                phase = Advance(phase, deltaTime, speed, source.Duration, source.Loop);
            }

            double mapped;
            if (TryMapByMarkers(phase, source, target, semantic, out mapped))
            {
                return Wrap01(mapped);
            }

            return phase;
        }

        /// <summary>
        /// 按时间推进归一化相位。
        /// </summary>
        /// <param name="phase">当前归一化时间。</param>
        /// <param name="deltaTime">时间增量（秒）。</param>
        /// <param name="speed">播放速度。</param>
        /// <param name="duration">片段时长（秒）。</param>
        /// <param name="loop">是否循环。</param>
        public static double Advance(double phase, double deltaTime, double speed, double duration, bool loop)
        {
            if (duration <= 0d || deltaTime == 0d)
            {
                return Clamp01(phase);
            }

            double next = phase + (deltaTime * speed) / duration;
            if (loop)
            {
                return Wrap01(next);
            }

            return Clamp01(next);
        }

        /// <summary>
        /// 使用同语义标记区间做比例映射。
        /// </summary>
        /// <param name="sourcePhase">源相位（已外推）。</param>
        /// <param name="source">源片段。</param>
        /// <param name="target">目标片段。</param>
        /// <param name="semantic">语义。</param>
        /// <param name="mappedPhase">映射后的目标相位。</param>
        /// <returns>成功映射返回 <c>true</c>。</returns>
        public static bool TryMapByMarkers(
            double sourcePhase,
            AnimationSyncClipEntry source,
            AnimationSyncClipEntry target,
            AnimationSyncSemantic semantic,
            out double mappedPhase)
        {
            mappedPhase = sourcePhase;

            if (!TryFindInterval(source.Markers, sourcePhase, semantic, out double sourceStart, out double sourceEnd))
            {
                return false;
            }

            if (!TryFindInterval(target.Markers, 0d, semantic, out double targetStart, out double targetEnd))
            {
                // 目标片段首段没有匹配区间时，用第一段（若存在任意标记）
                if (!TryFindFirstInterval(target.Markers, semantic, out targetStart, out targetEnd))
                {
                    return false;
                }
            }

            double sourceSpan = sourceEnd - sourceStart;
            if (sourceSpan <= 1e-9d)
            {
                return false;
            }

            double ratio = (sourcePhase - sourceStart) / sourceSpan;
            if (ratio < 0d)
            {
                ratio = 0d;
            }
            else if (ratio > 1d)
            {
                ratio = 1d;
            }

            mappedPhase = targetStart + ratio * (targetEnd - targetStart);
            return true;
        }

        private static bool TryFindInterval(
            System.Collections.Generic.IReadOnlyList<AnimationSyncMarker> markers,
            double phase,
            AnimationSyncSemantic semantic,
            out double start,
            out double end)
        {
            start = 0d;
            end = 0d;

            if (markers == null || markers.Count < 2)
            {
                return false;
            }

            // 收集匹配语义的标记时间
            var times = new System.Collections.Generic.List<double>(markers.Count);
            for (int i = 0; i < markers.Count; i++)
            {
                if (markers[i].Semantic == semantic)
                {
                    times.Add(markers[i].NormalizedTime);
                }
            }

            if (times.Count < 2)
            {
                return false;
            }

            for (int i = 0; i < times.Count - 1; i++)
            {
                if (phase >= times[i] && phase < times[i + 1])
                {
                    start = times[i];
                    end = times[i + 1];
                    return true;
                }
            }

            // 相位落在最后一个标记之后或第一个标记之前：用最后一段
            start = times[times.Count - 2];
            end = times[times.Count - 1];
            return true;
        }

        private static bool TryFindFirstInterval(
            System.Collections.Generic.IReadOnlyList<AnimationSyncMarker> markers,
            AnimationSyncSemantic semantic,
            out double start,
            out double end)
        {
            start = 0d;
            end = 0d;

            if (markers == null)
            {
                return false;
            }

            bool hasStart = false;
            for (int i = 0; i < markers.Count; i++)
            {
                if (markers[i].Semantic != semantic)
                {
                    continue;
                }

                if (!hasStart)
                {
                    start = markers[i].NormalizedTime;
                    hasStart = true;
                }
                else
                {
                    end = markers[i].NormalizedTime;
                    return end > start;
                }
            }

            return false;
        }

        private static double Wrap01(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return 0d;
            }

            double wrapped = value % 1d;
            if (wrapped < 0d)
            {
                wrapped += 1d;
            }

            return wrapped;
        }

        private static double Clamp01(double value)
        {
            if (double.IsNaN(value))
            {
                return 0d;
            }

            if (value < 0d)
            {
                return 0d;
            }

            if (value > 1d)
            {
                return 1d;
            }

            return value;
        }
    }
}
