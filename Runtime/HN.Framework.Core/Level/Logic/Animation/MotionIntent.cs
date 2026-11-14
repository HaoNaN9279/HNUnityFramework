namespace HN.Framework.Core.Level.Logic.Animation
{
    /// <summary>
    /// 运动意图：动画逻辑层 Layer5 的产物，单向交给移动系统（C16）消费。
    /// 表现层不消费该结构（根运动已从表现层移出）。
    /// </summary>
    public struct MotionIntent
    {
        /// <summary>本帧根位移增量（世界空间，米）。</summary>
        public AnimationVector RootDelta;

        /// <summary>本帧朝向增量（弧度，绕 Y 轴）。</summary>
        public double FacingDelta;

        /// <summary>本帧是否存在有效运动（无根运动片段时为 <c>false</c>）。</summary>
        public bool HasMotion;

        /// <summary>空运动意图。</summary>
        public static MotionIntent Empty => default;

        /// <summary>
        /// 创建运动意图。
        /// </summary>
        /// <param name="rootDelta">根位移增量。</param>
        /// <param name="facingDelta">朝向增量（弧度）。</param>
        public static MotionIntent Create(AnimationVector rootDelta, double facingDelta)
        {
            return new MotionIntent
            {
                RootDelta = rootDelta,
                FacingDelta = facingDelta,
                HasMotion = !rootDelta.IsZero || facingDelta != 0d,
            };
        }

        /// <summary>
        /// 叠加另一份运动意图。
        /// </summary>
        /// <param name="other">被叠加的意图。</param>
        public void Accumulate(in MotionIntent other)
        {
            RootDelta = RootDelta + other.RootDelta;
            FacingDelta += other.FacingDelta;
            HasMotion |= other.HasMotion;
        }

        /// <summary>
        /// 清空。
        /// </summary>
        public void Clear()
        {
            RootDelta = AnimationVector.Zero;
            FacingDelta = 0d;
            HasMotion = false;
        }

        /// <inheritdoc />
        public override string ToString() => $"MotionIntent(delta={RootDelta}, facing={FacingDelta:0.###}, has={HasMotion})";
    }
}
