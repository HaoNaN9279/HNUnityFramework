using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation
{
    /// <summary>
    /// 单个动画层的快照。表现层按 <see cref="StateHash"/> 找到 clip，按 <see cref="NormalizedTime"/> 设置时间，
    /// 按 <see cref="Weight"/> 设置权重。
    /// </summary>
    public struct AnimationLayerSnapshot
    {
        /// <summary>层索引。</summary>
        public int LayerIndex;

        /// <summary>AvatarMask 索引（0 表示不使用遮罩）。</summary>
        public int MaskId;

        /// <summary>本层当前状态哈希。</summary>
        public int StateHash;

        /// <summary>归一化时间 [0,1)。</summary>
        public double NormalizedTime;

        /// <summary>混合权重 [0,1]。</summary>
        public double Weight;

        /// <summary>是否循环。</summary>
        public bool Loop;

        /// <summary>层混合模式。</summary>
        public AnimationLayerBlendMode BlendMode;
    }

    /// <summary>
    /// Montage 层快照。表现层据此在对应槽位叠加 Montage 动画。
    /// </summary>
    public struct AnimationMontageLayerSnapshot
    {
        /// <summary>Montage 哈希。</summary>
        public int MontageHash;

        /// <summary>归一化时间 [0,1]。</summary>
        public double NormalizedTime;

        /// <summary>权重 [0,1]。</summary>
        public double Weight;

        /// <summary>占用槽位。</summary>
        public AnimationMontageSlot Slot;

        /// <summary>AvatarMask 索引（0 表示不使用遮罩）。</summary>
        public int MaskId;
    }

    /// <summary>
    /// Additive 层快照。
    /// </summary>
    public struct AnimationAdditiveLayerSnapshot
    {
        /// <summary>Additive 片段哈希。</summary>
        public int ClipHash;

        /// <summary>叠加权重 [0,1]。</summary>
        public double Weight;

        /// <summary>AvatarMask 索引（0 表示不使用遮罩）。</summary>
        public int MaskId;
    }

    /// <summary>
    /// 帧事件。由逻辑层在归一化时间跨越事件点时产生，不等 Playable 回调。
    /// </summary>
    public struct AnimationFrameEvent
    {
        /// <summary>事件哈希。</summary>
        public int EventHash;

        /// <summary>事件负载（可为 <c>null</c>）。</summary>
        public string Payload;

        /// <summary>触发时的归一化时间。</summary>
        public double NormalizedTime;

        /// <summary>产生事件的状态哈希。</summary>
        public int StateHash;

        /// <inheritdoc />
        public override string ToString() => $"Event({EventHash} @ {NormalizedTime:0.###} from {StateHash})";
    }

    /// <summary>
    /// 动画状态快照：动画逻辑层对表现层的唯一输出契约（配合 <see cref="MotionIntent"/> 单向交给移动系统）。
    /// </summary>
    /// <remarks>
    /// <see cref="Version"/> 仅在发生结构性变化（状态切换、层数量变化、Montage 增删）时递增，
    /// 表现层据此决定是否重建 PlayableGraph；每帧变化的权重/时间通过 <see cref="Layers"/> 等集合读取，不触发重建。
    /// </remarks>
    public sealed class AnimationStateSnapshot
    {
        /// <summary>当前主导状态哈希。</summary>
        public int DominantStateHash;

        /// <summary>主导状态归一化时间 [0,1)。</summary>
        public double NormalizedTime;

        /// <summary>当前播放速度倍率。</summary>
        public double Speed = 1d;

        /// <summary>最近一次过渡使用的策略。</summary>
        public AnimationTransitionPolicy TransitionPolicy;

        /// <summary>最近一次过渡时长（秒，0 表示自适应）。</summary>
        public double TransitionDuration;

        /// <summary>过渡前的状态哈希（无过渡时为 0）。</summary>
        public int PreviousStateHash;

        /// <summary>过渡进度 [0,1]，1 表示过渡完成。</summary>
        public double TransitionProgress = 1d;

        /// <summary>是否处于过渡中。</summary>
        public bool IsTransitioning;

        /// <summary>当前 LOD 档位（由表现层回写，逻辑层用于裁剪帧事件等）。</summary>
        public AnimationLodLevel LodLevel;

        /// <summary>动画层列表（复用实例，勿缓存引用）。</summary>
        public readonly List<AnimationLayerSnapshot> Layers = new List<AnimationLayerSnapshot>(4);

        /// <summary>Montage 层列表（复用实例）。</summary>
        public readonly List<AnimationMontageLayerSnapshot> Montages = new List<AnimationMontageLayerSnapshot>(2);

        /// <summary>Additive 层列表（复用实例）。</summary>
        public readonly List<AnimationAdditiveLayerSnapshot> Additives = new List<AnimationAdditiveLayerSnapshot>(4);

        /// <summary>本帧事件列表（复用实例，每帧开头清空）。</summary>
        public readonly List<AnimationFrameEvent> Events = new List<AnimationFrameEvent>(4);

        /// <summary>快照版本号。结构性变化时递增。</summary>
        public int Version { get; private set; }

        /// <summary>
        /// 标记结构性变化，版本号递增。
        /// </summary>
        public void MarkStructureChanged()
        {
            Version++;
        }

        /// <summary>
        /// 清空每帧事件。
        /// </summary>
        public void ClearEvents()
        {
            Events.Clear();
        }

        /// <summary>
        /// 清空所有层。
        /// </summary>
        public void ClearLayers()
        {
            Layers.Clear();
            Montages.Clear();
            Additives.Clear();
        }

        /// <summary>
        /// 设置（覆盖）某一层级快照；索引越界时自动扩容。
        /// </summary>
        /// <param name="index">层索引。</param>
        /// <param name="layer">层内容。</param>
        public void SetLayer(int index, in AnimationLayerSnapshot layer)
        {
            while (Layers.Count <= index)
            {
                Layers.Add(default);
            }

            Layers[index] = layer;
        }

        /// <summary>
        /// 查找指定层索引的快照。
        /// </summary>
        /// <param name="index">层索引。</param>
        /// <param name="layer">查找到的层。</param>
        /// <returns>存在返回 <c>true</c>。</returns>
        public bool TryGetLayer(int index, out AnimationLayerSnapshot layer)
        {
            if (index < 0 || index >= Layers.Count)
            {
                layer = default;
                return false;
            }

            layer = Layers[index];
            return true;
        }
    }
}
