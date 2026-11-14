using System;

namespace HN.Framework.Core.Level.Logic.Animation.Transition
{
    /// <summary>
    /// 过渡运行时状态：记录策略、时长、进度，并提供惯性化曲线的求值入口。
    /// </summary>
    /// <remarks>
    /// 逻辑层只维护「过渡的时间语义」与「周期换算」，真正的逐骨骼 offset/velocity 由表现层持有
    /// （<c>InertializationPlayable</c>），本类通过 <see cref="EvaluateInertializedOffset"/> 提供一致的曲线。
    /// </remarks>
    public sealed class AnimationTransitionState
    {
        /// <summary>当前策略。</summary>
        public AnimationTransitionPolicy Policy { get; private set; }

        /// <summary>过渡时长（秒）。0 表示立即完成。</summary>
        public double Duration { get; private set; }

        /// <summary>已进行时间（秒）。</summary>
        public double Elapsed { get; private set; }

        /// <summary>过渡起始状态哈希。</summary>
        public int FromStateHash { get; private set; }

        /// <summary>过渡目标状态哈希。</summary>
        public int ToStateHash { get; private set; }

        /// <summary>是否处于过渡中。</summary>
        public bool IsActive { get; private set; }

        /// <summary>过渡进度 [0,1]。</summary>
        public double Progress
        {
            get
            {
                if (!IsActive)
                {
                    return 1d;
                }

                if (Duration <= 0d)
                {
                    return 1d;
                }

                double progress = Elapsed / Duration;
                return progress >= 1d ? 1d : progress;
            }
        }

        /// <summary>
        /// 交叉淡入淡出时源状态的权重。
        /// </summary>
        public double SourceWeight
        {
            get { return Policy == AnimationTransitionPolicy.CrossFade ? 1d - Progress : (IsActive ? 1d : 0d); }
        }

        /// <summary>
        /// 目标状态的权重。惯性化策略下目标状态始终是 1（offset 由表现层叠加）。
        /// </summary>
        public double TargetWeight
        {
            get { return Policy == AnimationTransitionPolicy.CrossFade ? Progress : 1d; }
        }

        /// <summary>
        /// 开始一次过渡。
        /// </summary>
        /// <param name="policy">过渡策略。</param>
        /// <param name="duration">过渡时长（秒）。&lt;= 0 表示立即完成。</param>
        /// <param name="fromStateHash">起始状态哈希。</param>
        /// <param name="toStateHash">目标状态哈希。</param>
        public void Begin(AnimationTransitionPolicy policy, double duration, int fromStateHash, int toStateHash)
        {
            Policy = policy;
            Duration = duration < 0d ? 0d : duration;
            Elapsed = 0d;
            FromStateHash = fromStateHash;
            ToStateHash = toStateHash;
            IsActive = policy != AnimationTransitionPolicy.None && Duration > 0d;
        }

        /// <summary>
        /// 以「姿态差自适应时长」开始一次惯性化过渡。
        /// </summary>
        /// <param name="basePeriod">基准周期（秒）。</param>
        /// <param name="deltaMagnitude">姿态差幅度。</param>
        /// <param name="minPeriod">最小周期。</param>
        /// <param name="maxPeriod">最大周期。</param>
        /// <param name="scale">差值缩放系数。</param>
        /// <param name="fromStateHash">起始状态哈希。</param>
        /// <param name="toStateHash">目标状态哈希。</param>
        public void BeginAdaptive(double basePeriod, double deltaMagnitude, double minPeriod, double maxPeriod, double scale, int fromStateHash, int toStateHash)
        {
            double period = InertializationCurve.ResolvePeriod(basePeriod, deltaMagnitude, minPeriod, maxPeriod, scale);
            Begin(AnimationTransitionPolicy.Inertialization, period, fromStateHash, toStateHash);
        }

        /// <summary>
        /// 推进时间。
        /// </summary>
        /// <param name="deltaTime">帧间隔（秒）。</param>
        public void Tick(double deltaTime)
        {
            if (!IsActive)
            {
                return;
            }

            if (deltaTime > 0d)
            {
                Elapsed += deltaTime;
            }

            if (Elapsed >= Duration)
            {
                Complete();
            }
        }

        /// <summary>
        /// 立即完成过渡。
        /// </summary>
        public void Complete()
        {
            IsActive = false;
            Elapsed = Duration;
        }

        /// <summary>
        /// 取消过渡（不改变状态归属）。
        /// </summary>
        public void Cancel()
        {
            IsActive = false;
            Elapsed = 0d;
            Duration = 0d;
            Policy = AnimationTransitionPolicy.None;
        }

        /// <summary>
        /// 求惯性化曲线当前的剩余偏移量。
        /// </summary>
        /// <param name="initialOffset">过渡开始时的姿态偏移。</param>
        /// <param name="initialVelocity">过渡开始时的姿态变化速率。</param>
        public double EvaluateInertializedOffset(double initialOffset, double initialVelocity)
        {
            if (Policy != AnimationTransitionPolicy.Inertialization || Duration <= 0d)
            {
                return 0d;
            }

            return InertializationCurve.Evaluate(initialOffset, initialVelocity, Duration, Elapsed);
        }

        /// <summary>
        /// 求惯性化曲线当前的瞬时变化率。
        /// </summary>
        /// <param name="initialOffset">过渡开始时的姿态偏移。</param>
        /// <param name="initialVelocity">过渡开始时的姿态变化速率。</param>
        public double EvaluateInertializedVelocity(double initialOffset, double initialVelocity)
        {
            if (Policy != AnimationTransitionPolicy.Inertialization || Duration <= 0d)
            {
                return 0d;
            }

            return InertializationCurve.EvaluateVelocity(initialOffset, initialVelocity, Duration, Elapsed);
        }

        /// <summary>
        /// 重置为无过渡状态。
        /// </summary>
        public void Reset()
        {
            Policy = AnimationTransitionPolicy.None;
            Duration = 0d;
            Elapsed = 0d;
            FromStateHash = 0;
            ToStateHash = 0;
            IsActive = false;
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return $"Transition({Policy}, {FromStateHash}->{ToStateHash}, {Progress:0.##}, active={IsActive})";
        }
    }
}
