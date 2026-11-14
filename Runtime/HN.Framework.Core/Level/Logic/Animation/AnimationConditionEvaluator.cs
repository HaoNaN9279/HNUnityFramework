namespace HN.Framework.Core.Level.Logic.Animation
{
    /// <summary>
    /// 转换条件求值器：把数据化的 <see cref="AnimationCondition"/> 与世界快照比较。
    /// 纯函数、无分配，可在逻辑层每帧对少量状态调用。
    /// </summary>
    public static class AnimationConditionEvaluator
    {
        /// <summary>
        /// 求值单个条件。
        /// </summary>
        /// <param name="condition">条件。</param>
        /// <param name="world">世界快照。</param>
        /// <param name="normalizedTime">当前状态归一化时间。</param>
        /// <param name="stateFinished">当前状态是否已播放到末尾。</param>
        public static bool Evaluate(in AnimationCondition condition, in AnimationWorldSnapshot world, double normalizedTime, bool stateFinished)
        {
            switch (condition.Kind)
            {
                case AnimationConditionKind.Always:
                    return true;
                case AnimationConditionKind.Grounded:
                    return world.Grounded;
                case AnimationConditionKind.Airborne:
                    return !world.Grounded;
                case AnimationConditionKind.SpeedAbove:
                    return world.PlanarSpeed > condition.Threshold;
                case AnimationConditionKind.SpeedBelow:
                    return world.PlanarSpeed < condition.Threshold;
                case AnimationConditionKind.MoveInputAbove:
                    return world.MoveInputStrength > condition.Threshold;
                case AnimationConditionKind.HasTag:
                    return world.HasTagIndex(condition.TagIndex);
                case AnimationConditionKind.MissingTag:
                    return !world.HasTagIndex(condition.TagIndex);
                case AnimationConditionKind.NormalizedTimeAbove:
                    return normalizedTime > condition.Threshold;
                case AnimationConditionKind.StateFinished:
                    return stateFinished;
                default:
                    return false;
            }
        }
    }
}
