using System;

namespace HN.Framework.Core.Level.Logic.Animation.Transition
{
    /// <summary>
    /// 惯性化（Inertialization）使用的最小二阶阻尼曲线工具。
    /// </summary>
    /// <remarks>
    /// 采用临界阻尼（critical damping）解析解：
    /// <c>x(t) = (x0 + (v0 + ω·x0) · t) · e^(−ω·t)</c>，其中 <c>ω = 2π / period</c>。
    /// 该解在 t=0 处导数为 v0，t→∞ 收敛到 0，无需数值积分，帧率无关且可重复求值。
    /// </remarks>
    public static class InertializationCurve
    {
        /// <summary>
        /// 由周期求角频率 ω = 2π / period。
        /// </summary>
        /// <param name="period">收敛周期（秒），必须大于 0。</param>
        public static double Omega(double period)
        {
            if (period <= 0d)
            {
                return 0d;
            }

            return (2d * Math.PI) / period;
        }

        /// <summary>
        /// 求临界阻尼曲线在 <paramref name="elapsed"/> 时刻的剩余偏移。
        /// </summary>
        /// <param name="initialOffset">初始偏移 x0。</param>
        /// <param name="initialVelocity">初始速度 v0。</param>
        /// <param name="period">收敛周期（秒）。</param>
        /// <param name="elapsed">已经过时间（秒）。</param>
        /// <returns>当前剩余偏移。</returns>
        public static double Evaluate(double initialOffset, double initialVelocity, double period, double elapsed)
        {
            if (period <= 0d || elapsed < 0d)
            {
                return 0d;
            }

            double omega = Omega(period);
            double decay = Math.Exp(-omega * elapsed);
            return (initialOffset + (initialVelocity + omega * initialOffset) * elapsed) * decay;
        }

        /// <summary>
        /// 求临界阻尼曲线的瞬时变化率（对时间求导），用于下一帧的 velocity 更新。
        /// </summary>
        /// <param name="initialOffset">初始偏移 x0。</param>
        /// <param name="initialVelocity">初始速度 v0。</param>
        /// <param name="period">收敛周期（秒）。</param>
        /// <param name="elapsed">已经过时间（秒）。</param>
        public static double EvaluateVelocity(double initialOffset, double initialVelocity, double period, double elapsed)
        {
            if (period <= 0d || elapsed < 0d)
            {
                return 0d;
            }

            double omega = Omega(period);
            double decay = Math.Exp(-omega * elapsed);
            // d/dt [(x0 + (v0 + ωx0)t) e^{-ωt}] = (v0 + ωx0) e^{-ωt} − ω (x0 + (v0 + ωx0)t) e^{-ωt}
            return ((initialVelocity + omega * initialOffset) - omega * (initialOffset + (initialVelocity + omega * initialOffset) * elapsed)) * decay;
        }

        /// <summary>
        /// 由姿态差自动推导过渡周期：<c>clamp(basePeriod * (1 + scale·delta), min, max)</c>。
        /// 差值越大过渡越慢，避免剧烈切变；差值接近 0 时退化为最小周期。
        /// </summary>
        /// <param name="basePeriod">基准周期（秒）。</param>
        /// <param name="deltaMagnitude">姿态差幅度（单位与骨骼旋转/位移一致，通常为弧度或米）。</param>
        /// <param name="minPeriod">最小周期。</param>
        /// <param name="maxPeriod">最大周期。</param>
        /// <param name="scale">差值缩放系数。</param>
        public static double ResolvePeriod(double basePeriod, double deltaMagnitude, double minPeriod, double maxPeriod, double scale)
        {
            double period = basePeriod * (1d + scale * Math.Abs(deltaMagnitude));
            if (period < minPeriod)
            {
                return minPeriod;
            }

            if (period > maxPeriod)
            {
                return maxPeriod;
            }

            return period;
        }

        /// <summary>
        /// 平滑阶跃函数 smoothstep(t)：在 [0,1] 内三次平滑，超出范围自动截断。
        /// 用于运动扭曲的补偿权重。
        /// </summary>
        /// <param name="t">归一化进度。</param>
        public static double SmoothStep(double t)
        {
            if (t <= 0d)
            {
                return 0d;
            }

            if (t >= 1d)
            {
                return 1d;
            }

            return t * t * (3d - 2d * t);
        }
    }
}
