namespace HN.Framework.Core.Level.Logic.Animation
{
    /// <summary>
    /// 动画状态请求：动画逻辑层 Layer2 的产物，由 Layer3 请求层过滤与仲裁。
    /// </summary>
    public struct AnimationRequest
    {
        /// <summary>目标状态哈希（必需）。</summary>
        public int StateHash;

        /// <summary>优先级，数值越大越优先。默认 0。</summary>
        public byte Priority;

        /// <summary>请求来源，用于仲裁追踪与调试。</summary>
        public AnimationRequestSource Source;

        /// <summary>过渡时长（秒）。0 表示由动画层自适应。</summary>
        public double TransitionDuration;

        /// <summary>过渡策略。默认 <see cref="AnimationTransitionPolicy.Inertialization"/>。</summary>
        public AnimationTransitionPolicy Policy;

        /// <summary>目标状态层索引（多状态机时使用）。默认 0。</summary>
        public int LayerIndex;

        /// <summary>是否强制从头播放（忽略同步相位匹配）。</summary>
        public bool Restart;

        /// <summary>
        /// 创建请求。
        /// </summary>
        /// <param name="stateHash">目标状态哈希。</param>
        /// <param name="priority">优先级。</param>
        /// <param name="source">请求来源。</param>
        public static AnimationRequest Create(int stateHash, byte priority = 0, AnimationRequestSource source = AnimationRequestSource.Gameplay)
        {
            return new AnimationRequest
            {
                StateHash = stateHash,
                Priority = priority,
                Source = source,
                TransitionDuration = 0d,
                Policy = AnimationTransitionPolicy.Inertialization,
                LayerIndex = 0,
                Restart = false,
            };
        }

        /// <inheritdoc />
        public override string ToString() => $"Request(state={StateHash}, prio={Priority}, src={Source})";
    }
}
