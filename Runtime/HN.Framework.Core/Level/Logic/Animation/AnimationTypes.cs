using System;

namespace HN.Framework.Core.Level.Logic.Animation
{
    /// <summary>
    /// 动画模块的哈希工具。所有动画名（状态/片段/参数/事件）统一用 32 位整数哈希在运行时传递，
    /// 避免逻辑层出现字符串比较，保证确定性与低开销。
    /// </summary>
    public static class AnimationHash
    {
        /// <summary>
        /// 空哈希（表示无效）。
        /// </summary>
        public const int Empty = 0;

        /// <summary>
        /// 使用 FNV-1a 计算字符串哈希。结果恒不为 <see cref="Empty"/>。
        /// </summary>
        /// <param name="value">原始名称。</param>
        /// <returns>32 位哈希。</returns>
        public static int Compute(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return Empty;
            }

            unchecked
            {
                const uint offset = 2166136261u;
                const uint prime = 16777619u;

                uint hash = offset;
                for (int i = 0; i < value.Length; i++)
                {
                    hash ^= value[i];
                    hash *= prime;
                }

                // 0 保留为无效值
                return hash == 0u ? 1 : (int)hash;
            }
        }
    }

    /// <summary>
    /// 动画 LOD 档位。逻辑层保留该档位语义，表现层按档位裁剪计算与骨骼。
    /// </summary>
    public enum AnimationLodLevel
    {
        /// <summary>全精度：每帧更新，全部骨骼与 IK。</summary>
        Full = 0,

        /// <summary>降精度：裁剪末端骨骼与部分 IK。</summary>
        Reduced = 1,

        /// <summary>简化：事件驱动更新，仅核心骨骼。</summary>
        Simplified = 2,

        /// <summary>剔除：停止计算，冻结在最后姿态。</summary>
        Culled = 3,
    }

    /// <summary>
    /// 动画请求来源。用于 Layer3 请求层的过滤与仲裁追踪。
    /// </summary>
    public enum AnimationRequestSource
    {
        /// <summary>未标注来源。</summary>
        Unknown = 0,

        /// <summary>游戏逻辑代码直接请求。</summary>
        Gameplay = 1,

        /// <summary>Locomotion 层根据速度/输入自动请求。</summary>
        Locomotion = 2,

        /// <summary>Montage 系统请求。</summary>
        Montage = 3,

        /// <summary>网络同步驱动。</summary>
        Network = 4,

        /// <summary>程序化叠加系统请求。</summary>
        Procedural = 5,

        /// <summary>脚本/编辑器调试请求。</summary>
        Script = 6,
    }

    /// <summary>
    /// 过渡策略。决定状态切换时表现层如何衔接两段动画。
    /// </summary>
    public enum AnimationTransitionPolicy
    {
        /// <summary>硬切，不做过渡。</summary>
        None = 0,

        /// <summary>交叉淡入淡出。</summary>
        CrossFade = 1,

        /// <summary>惯性化（Inertialization），默认策略。</summary>
        Inertialization = 2,
    }

    /// <summary>
    /// 动画层混合模式。
    /// </summary>
    public enum AnimationLayerBlendMode
    {
        /// <summary>覆盖式混合。</summary>
        Override = 0,

        /// <summary>叠加式混合。</summary>
        Additive = 1,
    }

    /// <summary>
    /// 同步组相位匹配模式。
    /// </summary>
    public enum AnimationSyncMatchMode
    {
        /// <summary>直接归一化时间传递。</summary>
        Direct = 0,

        /// <summary>预测式匹配（默认）：先按速度外推再匹配。</summary>
        Predictive = 1,

        /// <summary>落脚点（FootPlant）匹配。</summary>
        FootPlant = 2,
    }

    /// <summary>
    /// 同步标记语义。用于跨片段相位对齐。
    /// </summary>
    public enum AnimationSyncSemantic
    {
        /// <summary>自定义语义。</summary>
        Custom = 0,

        /// <summary>左脚着地。</summary>
        FootPlantLeft = 1,

        /// <summary>右脚着地。</summary>
        FootPlantRight = 2,
    }

    /// <summary>
    /// Montage 占用槽位。
    /// </summary>
    public enum AnimationMontageSlot
    {
        /// <summary>全身槽位，会抑制 Locomotion。</summary>
        FullBody = 0,

        /// <summary>上半身槽位，保留下半身运动。</summary>
        UpperBody = 1,

        /// <summary>叠加槽位。</summary>
        Additive = 2,
    }

    /// <summary>
    /// 运动扭曲（Motion Warping）的类型。
    /// </summary>
    public enum AnimationWarpType
    {
        /// <summary>仅位移校正。</summary>
        Translation = 0,

        /// <summary>仅朝向校正。</summary>
        Rotation = 1,

        /// <summary>位移与朝向同时校正。</summary>
        Combined = 2,
    }

    /// <summary>
    /// 骨骼 LOD 层级。T0 为核心骨，必须保留；T2 为末端骨，最先被剔除。
    /// </summary>
    public enum AnimationBoneLodTier
    {
        /// <summary>核心骨骼（root/hips/spine/head/四肢主链）。</summary>
        Core = 0,

        /// <summary>次末端骨骼（手/脚/上臂等）。</summary>
        Secondary = 1,

        /// <summary>末端骨骼（手指/脚趾/尾巴/飘带/面部）。</summary>
        Terminal = 2,
    }

    /// <summary>
    /// 逻辑层动画更新策略（由 LOD 档位决定）。
    /// </summary>
    public enum AnimationUpdatePolicy
    {
        /// <summary>每帧更新。</summary>
        EveryFrame = 0,

        /// <summary>降频更新，每 N 帧一次。</summary>
        Throttled = 1,

        /// <summary>事件驱动更新，仅在有请求时更新。</summary>
        EventDriven = 2,

        /// <summary>暂停更新（使用 SetSpeed(0) 语义，不调用 Pause）。</summary>
        Paused = 3,
    }

    /// <summary>
    /// 状态转换条件类型。条件以纯数据描述，便于序列化与确定性求值。
    /// </summary>
    public enum AnimationConditionKind
    {
        /// <summary>恒为真。</summary>
        Always = 0,

        /// <summary>地面状态为真。</summary>
        Grounded = 1,

        /// <summary>地面状态为假。</summary>
        Airborne = 2,

        /// <summary>水平速度大于阈值。</summary>
        SpeedAbove = 3,

        /// <summary>水平速度小于阈值。</summary>
        SpeedBelow = 4,

        /// <summary>移动输入强度大于阈值。</summary>
        MoveInputAbove = 5,

        /// <summary>持有指定 GameplayTag（层级匹配）。</summary>
        HasTag = 6,

        /// <summary>不持有指定 GameplayTag。</summary>
        MissingTag = 7,

        /// <summary>当前状态已播放到阈值归一化时间之后。</summary>
        NormalizedTimeAbove = 8,

        /// <summary>当前状态已播放完整一轮（非循环状态下即播放完毕）。</summary>
        StateFinished = 9,
    }

    /// <summary>
    /// 状态转换条件（纯数据）。
    /// </summary>
    [Serializable]
    public struct AnimationCondition
    {
        /// <summary>条件类型。</summary>
        public AnimationConditionKind Kind;

        /// <summary>阈值（速度/归一化时间等）。</summary>
        public double Threshold;

        /// <summary>标签的注册表索引（<see cref="AnimationConditionKind.HasTag"/> 等使用）。</summary>
        public int TagIndex;

        /// <summary>
        /// 创建恒真条件。
        /// </summary>
        public static AnimationCondition Always => new AnimationCondition { Kind = AnimationConditionKind.Always };

        /// <summary>
        /// 创建带阈值的数值条件。
        /// </summary>
        /// <param name="kind">条件类型。</param>
        /// <param name="threshold">阈值。</param>
        public static AnimationCondition Value(AnimationConditionKind kind, double threshold)
        {
            return new AnimationCondition { Kind = kind, Threshold = threshold };
        }

        /// <summary>
        /// 创建标签条件。
        /// </summary>
        /// <param name="kind">条件类型。</param>
        /// <param name="tagIndex">标签注册表索引。</param>
        public static AnimationCondition Tag(AnimationConditionKind kind, int tagIndex)
        {
            return new AnimationCondition { Kind = kind, TagIndex = tagIndex };
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return Kind == AnimationConditionKind.HasTag || Kind == AnimationConditionKind.MissingTag
                ? $"{Kind}({TagIndex})"
                : $"{Kind}({Threshold:0.###})";
        }
    }
}
