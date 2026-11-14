using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation
{
    /// <summary>
    /// 状态内的时间事件定义（归一化时间）。运行时由逻辑层在跨帧时自行触发，不等 Playable 回调。
    /// </summary>
    public sealed class AnimationStateEventDef
    {
        /// <summary>触发点归一化时间 [0,1]。</summary>
        public double NormalizedTime;

        /// <summary>事件哈希。</summary>
        public int EventHash;

        /// <summary>事件负载（可为 <c>null</c>）。</summary>
        public string Payload;

        /// <summary>是否只触发一次（循环状态下跨轮不重复触发）。</summary>
        public bool OncePerPlay;
    }

    /// <summary>
    /// 同步标记（SyncMarker）：描述片段内的语义锚点，用于跨片段相位对齐。
    /// </summary>
    public struct AnimationSyncMarker
    {
        /// <summary>归一化时间 [0,1]。</summary>
        public double NormalizedTime;

        /// <summary>语义。</summary>
        public AnimationSyncSemantic Semantic;
    }

    /// <summary>
    /// 状态转换定义（纯数据）。
    /// </summary>
    public sealed class AnimationTransitionDef
    {
        /// <summary>目标状态哈希。</summary>
        public int TargetStateHash;

        /// <summary>触发条件。</summary>
        public AnimationCondition Condition = AnimationCondition.Always;

        /// <summary>过渡时长（秒）。0 表示自适应。</summary>
        public double Duration;

        /// <summary>过渡策略。</summary>
        public AnimationTransitionPolicy Policy = AnimationTransitionPolicy.Inertialization;

        /// <summary>允许触发的最小归一化时间。</summary>
        public double MinNormalizedTime;

        /// <summary>允许触发的最大归一化时间（默认 1）。</summary>
        public double MaxNormalizedTime = 1d;

        /// <summary>转换优先级，数值越大越优先。同优先级按定义顺序。</summary>
        public int Priority;

        /// <summary>
        /// 创建转换定义。
        /// </summary>
        /// <param name="targetStateHash">目标状态哈希。</param>
        /// <param name="condition">触发条件。</param>
        public static AnimationTransitionDef Create(int targetStateHash, AnimationCondition condition)
        {
            return new AnimationTransitionDef
            {
                TargetStateHash = targetStateHash,
                Condition = condition,
            };
        }
    }

    /// <summary>
    /// 动画状态定义：一段 clip 的播放参数、时间事件、同步标记、根运动与出边转换。
    /// </summary>
    public sealed class AnimationStateDef
    {
        /// <summary>状态哈希。</summary>
        public int Hash;

        /// <summary>状态名称（仅调试用）。</summary>
        public string Name;

        /// <summary>对应 clip 哈希。</summary>
        public int ClipHash;

        /// <summary>clip 时长（秒）。&lt;= 0 时视为无限时长。</summary>
        public double Duration;

        /// <summary>是否循环。</summary>
        public bool Loop = true;

        /// <summary>播放速度倍率。</summary>
        public double Speed = 1d;

        /// <summary>请求优先级。外部请求的优先级低于该值时不会打断本状态。</summary>
        public byte Priority;

        /// <summary>默认过渡策略（用于进入本状态时）。</summary>
        public AnimationTransitionPolicy TransitionPolicy = AnimationTransitionPolicy.Inertialization;

        /// <summary>默认过渡时长（秒，0 表示自适应）。</summary>
        public double TransitionDuration;

        /// <summary>整段 clip 的根运动位移（世界空间，米）。</summary>
        public AnimationVector RootMotionDelta;

        /// <summary>整段 clip 的根运动朝向增量（弧度）。</summary>
        public double RootMotionFacingDelta;

        /// <summary>是否启用同步组相位匹配。</summary>
        public bool UseSyncMatch;

        /// <summary>同步组哈希（0 表示不属于任何同步组）。</summary>
        public int SyncGroupHash;

        /// <summary>时间事件。</summary>
        public readonly List<AnimationStateEventDef> Events = new List<AnimationStateEventDef>();

        /// <summary>同步标记。</summary>
        public readonly List<AnimationSyncMarker> SyncMarkers = new List<AnimationSyncMarker>();

        /// <summary>出边转换。</summary>
        public readonly List<AnimationTransitionDef> Transitions = new List<AnimationTransitionDef>();

        /// <summary>
        /// 添加时间事件。
        /// </summary>
        /// <param name="normalizedTime">归一化时间。</param>
        /// <param name="eventHash">事件哈希。</param>
        /// <param name="payload">负载。</param>
        /// <param name="oncePerPlay">是否每轮只触发一次。</param>
        public void AddEvent(double normalizedTime, int eventHash, string payload = null, bool oncePerPlay = false)
        {
            Events.Add(new AnimationStateEventDef
            {
                NormalizedTime = normalizedTime,
                EventHash = eventHash,
                Payload = payload,
                OncePerPlay = oncePerPlay,
            });
        }

        /// <summary>
        /// 添加同步标记。
        /// </summary>
        /// <param name="normalizedTime">归一化时间。</param>
        /// <param name="semantic">语义。</param>
        public void AddSyncMarker(double normalizedTime, AnimationSyncSemantic semantic)
        {
            SyncMarkers.Add(new AnimationSyncMarker { NormalizedTime = normalizedTime, Semantic = semantic });
        }

        /// <inheritdoc />
        public override string ToString() => $"State({Name ?? Hash.ToString()}, dur={Duration:0.###}, loop={Loop})";
    }

    /// <summary>
    /// 动画状态机定义：状态集合 + 默认状态。纯数据，可在编辑器/配置中构建。
    /// </summary>
    public sealed class AnimationStateMachineDef
    {
        /// <summary>状态机哈希。</summary>
        public int Hash;

        /// <summary>名称（仅调试用）。</summary>
        public string Name;

        /// <summary>默认（入口）状态哈希。</summary>
        public int DefaultStateHash;

        private readonly List<AnimationStateDef> _states = new List<AnimationStateDef>();
        private readonly Dictionary<int, AnimationStateDef> _stateMap = new Dictionary<int, AnimationStateDef>();

        /// <summary>状态数量。</summary>
        public int StateCount
        {
            get { return _states.Count; }
        }

        /// <summary>状态列表（只读）。</summary>
        public IReadOnlyList<AnimationStateDef> States
        {
            get { return _states; }
        }

        /// <summary>
        /// 添加状态。哈希为空或重复时返回 <c>false</c>。
        /// </summary>
        /// <param name="state">状态定义。</param>
        /// <returns>添加成功返回 <c>true</c>。</returns>
        public bool AddState(AnimationStateDef state)
        {
            if (state == null || state.Hash == AnimationHash.Empty || _stateMap.ContainsKey(state.Hash))
            {
                return false;
            }

            _states.Add(state);
            _stateMap.Add(state.Hash, state);
            return true;
        }

        /// <summary>
        /// 按哈希查找状态。
        /// </summary>
        /// <param name="hash">状态哈希。</param>
        /// <returns>找到返回状态定义，否则返回 <c>null</c>。</returns>
        public AnimationStateDef GetState(int hash)
        {
            AnimationStateDef state;
            return _stateMap.TryGetValue(hash, out state) ? state : null;
        }

        /// <summary>
        /// 是否包含指定状态。
        /// </summary>
        /// <param name="hash">状态哈希。</param>
        public bool ContainsState(int hash) => _stateMap.ContainsKey(hash);

        /// <summary>
        /// 清空所有状态。
        /// </summary>
        public void Clear()
        {
            _states.Clear();
            _stateMap.Clear();
        }
    }
}
