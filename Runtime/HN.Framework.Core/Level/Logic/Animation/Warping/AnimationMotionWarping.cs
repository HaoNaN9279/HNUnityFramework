namespace HN.Framework.Core.Level.Logic.Animation.Warping
{
    /// <summary>
    /// 运动扭曲运行时：用「对齐补偿」代替改动画曲线。
    /// </summary>
    /// <remarks>
    /// 补偿公式（文档 14）：<c>G = D − D_anim</c>，
    /// 每帧 <c>warpedDelta = originalDelta + G · Δalpha</c>，
    /// 其中 <c>alpha = smoothstep((t − t0) / (t1 − t0))</c>。
    /// 采用增量式补偿，保证窗口结束时总补偿恰好等于 G，且不会在窗口切换时跳变。
    /// </remarks>
    public sealed class AnimationMotionWarping
    {
        private readonly System.Collections.Generic.List<double> _lastAlpha = new System.Collections.Generic.List<double>();

        /// <summary>当前定义。</summary>
        public MotionWarpingDef Def { get; private set; }

        /// <summary>起始目标（捕获时快照）。</summary>
        public AnimationWarpTarget Start { get; private set; }

        /// <summary>结束目标。</summary>
        public AnimationWarpTarget Target { get; private set; }

        /// <summary>本次片段动画曲线自带的根位移总量。</summary>
        public AnimationVector AnimatorTotalDelta { get; private set; }

        /// <summary>本次片段动画曲线自带的朝向总量（弧度）。</summary>
        public double AnimatorTotalFacing { get; private set; }

        /// <summary>补偿总量（世界空间）。</summary>
        public AnimationVector Compensation { get; private set; }

        /// <summary>朝向补偿总量（弧度）。</summary>
        public double FacingCompensation { get; private set; }

        /// <summary>是否处于扭曲中。</summary>
        public bool IsActive { get; private set; }

        /// <summary>
        /// 开始一次扭曲。
        /// </summary>
        /// <param name="def">扭曲定义。</param>
        /// <param name="start">起始位置/朝向。</param>
        /// <param name="target">目标位置/朝向。</param>
        /// <param name="animatorTotalDelta">片段动画自带的根位移总量。</param>
        /// <param name="animatorTotalFacing">片段动画自带的朝向总量（弧度）。</param>
        public void Begin(MotionWarpingDef def, AnimationWarpTarget start, AnimationWarpTarget target, AnimationVector animatorTotalDelta, double animatorTotalFacing)
        {
            Def = def;
            Start = start;
            Target = target;
            AnimatorTotalDelta = animatorTotalDelta;
            AnimatorTotalFacing = animatorTotalFacing;

            AnimationVector desired = target.Position - start.Position;
            Compensation = desired - animatorTotalDelta;
            FacingCompensation = target.Facing - start.Facing - animatorTotalFacing;

            _lastAlpha.Clear();
            if (def != null)
            {
                for (int i = 0; i < def.Windows.Count; i++)
                {
                    _lastAlpha.Add(0d);
                }
            }

            IsActive = def != null && def.Windows.Count > 0;
        }

        /// <summary>
        /// 求值本帧的扭曲增量。
        /// </summary>
        /// <param name="normalizedTime">当前片段归一化时间。</param>
        /// <param name="originalDelta">动画曲线给出的根位移增量。</param>
        /// <param name="originalFacingDelta">动画曲线给出的朝向增量（弧度）。</param>
        public AnimationWarpResult Evaluate(double normalizedTime, AnimationVector originalDelta, double originalFacingDelta)
        {
            var result = new AnimationWarpResult
            {
                Delta = originalDelta,
                FacingDelta = originalFacingDelta,
                Active = false,
                Alpha = 0d,
            };

            if (!IsActive || Def == null)
            {
                return result;
            }

            for (int i = 0; i < Def.Windows.Count && i < _lastAlpha.Count; i++)
            {
                AnimationWarpWindow window = Def.Windows[i];
                double alpha = EvaluateAlpha(window, normalizedTime);
                double deltaAlpha = alpha - _lastAlpha[i];
                _lastAlpha[i] = alpha;

                if (deltaAlpha == 0d)
                {
                    continue;
                }

                result.Active = true;
                result.Alpha = alpha;

                if (window.Type == AnimationWarpType.Translation || window.Type == AnimationWarpType.Combined)
                {
                    result.Delta = result.Delta + Compensation * deltaAlpha;
                }

                if (window.Type == AnimationWarpType.Rotation || window.Type == AnimationWarpType.Combined)
                {
                    result.FacingDelta += FacingCompensation * deltaAlpha;
                }
            }

            return result;
        }

        /// <summary>
        /// 求指定窗口在给定时间下的进度（平滑后）。
        /// </summary>
        /// <param name="window">窗口。</param>
        /// <param name="normalizedTime">归一化时间。</param>
        public static double EvaluateAlpha(AnimationWarpWindow window, double normalizedTime)
        {
            if (window == null)
            {
                return 0d;
            }

            if (normalizedTime >= window.EndNormalizedTime)
            {
                return 1d;
            }

            if (normalizedTime <= window.StartNormalizedTime)
            {
                return 0d;
            }

            double length = window.Length;
            if (length <= 1e-9d)
            {
                return 1d;
            }

            double t = (normalizedTime - window.StartNormalizedTime) / length;
            return t * t * (3d - 2d * t);
        }

        /// <summary>
        /// 结束扭曲。
        /// </summary>
        public void End()
        {
            IsActive = false;
        }

        /// <summary>
        /// 完全重置。
        /// </summary>
        public void Reset()
        {
            Def = null;
            Start = default;
            Target = default;
            AnimatorTotalDelta = default;
            AnimatorTotalFacing = 0d;
            Compensation = default;
            FacingCompensation = 0d;
            _lastAlpha.Clear();
            IsActive = false;
        }
    }
}
