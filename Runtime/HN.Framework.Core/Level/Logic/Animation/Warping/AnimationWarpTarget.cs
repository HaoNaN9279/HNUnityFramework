namespace HN.Framework.Core.Level.Logic.Animation.Warping
{
    /// <summary>
    /// 运动扭曲目标：在世界空间中希望到达的位置与朝向。
    /// </summary>
    public struct AnimationWarpTarget
    {
        /// <summary>目标位置。</summary>
        public AnimationVector Position;

        /// <summary>目标朝向（弧度，绕 Y 轴）。</summary>
        public double Facing;

        /// <summary>
        /// 构造目标。
        /// </summary>
        public static AnimationWarpTarget Create(AnimationVector position, double facing)
        {
            return new AnimationWarpTarget { Position = position, Facing = facing };
        }
    }

    /// <summary>
    /// 运动扭曲的每帧求值结果。
    /// </summary>
    public struct AnimationWarpResult
    {
        /// <summary>最终根位移增量（已含扭曲补偿）。</summary>
        public AnimationVector Delta;

        /// <summary>最终朝向增量（弧度）。</summary>
        public double FacingDelta;

        /// <summary>本帧是否应用了扭曲。</summary>
        public bool Active;

        /// <summary>本帧窗口进度 [0,1]。</summary>
        public double Alpha;
    }

    /// <summary>
    /// 扭曲目标提供者：由玩法层实现，在运行时下发「本次动作应到达的落点/朝向」。
    /// </summary>
    public interface IAnimationWarpTargetProvider
    {
        /// <summary>
        /// 尝试获取扭曲目标。
        /// </summary>
        /// <param name="targetHash">目标标识（由玩法层定义，如攻击目标实体 Id）。</param>
        /// <param name="target">输出目标。</param>
        /// <returns>存在有效目标时返回 <c>true</c>。</returns>
        bool TryGetWarpTarget(int targetHash, out AnimationWarpTarget target);
    }

    /// <summary>
    /// 单个扭曲窗口：在片段的某个归一化时间区间内施加对齐补偿。
    /// </summary>
    public sealed class AnimationWarpWindow
    {
        /// <summary>窗口开始（归一化时间）。</summary>
        public double StartNormalizedTime;

        /// <summary>窗口结束（归一化时间）。</summary>
        public double EndNormalizedTime = 1d;

        /// <summary>扭曲类型。</summary>
        public AnimationWarpType Type = AnimationWarpType.Combined;

        /// <summary>
        /// 窗口时长。
        /// </summary>
        public double Length
        {
            get
            {
                double length = EndNormalizedTime - StartNormalizedTime;
                return length < 0d ? 0d : length;
            }
        }

        /// <summary>
        /// 判断是否包含指定时间。
        /// </summary>
        /// <param name="normalizedTime">归一化时间。</param>
        public bool Contains(double normalizedTime)
        {
            return normalizedTime >= StartNormalizedTime && normalizedTime <= EndNormalizedTime;
        }
    }

    /// <summary>
    /// 运动扭曲定义：一个片段可挂多个串联窗口。
    /// </summary>
    public sealed class MotionWarpingDef
    {
        /// <summary>定义哈希。</summary>
        public int Hash;

        /// <summary>名称（调试用）。</summary>
        public string Name;

        /// <summary>窗口列表（按时间升序）。</summary>
        public readonly System.Collections.Generic.List<AnimationWarpWindow> Windows = new System.Collections.Generic.List<AnimationWarpWindow>();

        /// <summary>
        /// 添加窗口并保持时间升序。
        /// </summary>
        public void AddWindow(double startNormalizedTime, double endNormalizedTime, AnimationWarpType type = AnimationWarpType.Combined)
        {
            var window = new AnimationWarpWindow
            {
                StartNormalizedTime = startNormalizedTime,
                EndNormalizedTime = endNormalizedTime,
                Type = type,
            };

            int index = 0;
            while (index < Windows.Count && Windows[index].StartNormalizedTime <= startNormalizedTime)
            {
                index++;
            }

            Windows.Insert(index, window);
        }
    }
}
