using HN.Framework.Core.Level;

namespace HN.Framework.Core.Level.Logic.Animation
{
    /// <summary>
    /// 世界快照：动画逻辑层 Layer1 的唯一输入。
    /// 由移动/输入/战斗等模块每帧写入，动画层只读取，不反向修改。
    /// </summary>
    public struct AnimationWorldSnapshot
    {
        /// <summary>世界空间速度（米/秒）。</summary>
        public AnimationVector Velocity;

        /// <summary>移动输入方向（未归一化，长度代表输入强度）。</summary>
        public AnimationVector MoveInput;

        /// <summary>是否站在地面上。</summary>
        public bool Grounded;

        /// <summary>当前表情/状态标签集合。可为 <c>null</c>，表示无标签。</summary>
        public GameplayTagContainer Tags;

        /// <summary>水平速度大小。</summary>
        public double PlanarSpeed
        {
            get { return Velocity.PlanarMagnitude; }
        }

        /// <summary>输入强度（<see cref="MoveInput"/> 的模长）。</summary>
        public double MoveInputStrength
        {
            get { return MoveInput.Magnitude; }
        }

        /// <summary>水平输入方向（已归一化）。</summary>
        public AnimationVector MoveDirection
        {
            get { return MoveInput.Normalized; }
        }

        /// <summary>
        /// 创建静止快照。
        /// </summary>
        public static AnimationWorldSnapshot Idle
        {
            get
            {
                return new AnimationWorldSnapshot
                {
                    Velocity = AnimationVector.Zero,
                    MoveInput = AnimationVector.Zero,
                    Grounded = true,
                    Tags = null,
                };
            }
        }

        /// <summary>
        /// 是否持有指定标签（层级匹配）。无标签容器时返回 <c>false</c>。
        /// </summary>
        /// <param name="tag">要查询的标签。</param>
        public bool HasTag(GameplayTag tag)
        {
            return Tags != null && Tags.HasTag(tag);
        }

        /// <summary>
        /// 是否持有指定标签（按 TableIndex 查询，供数据驱动的转换条件使用）。
        /// </summary>
        /// <param name="tableIndex">标签在定义表中的索引。</param>
        public bool HasTagIndex(int tableIndex)
        {
            return Tags != null && Tags.HasTag(new GameplayTag(tableIndex, 0));
        }
    }
}
