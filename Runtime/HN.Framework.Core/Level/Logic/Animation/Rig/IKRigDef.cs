using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Rig
{
    /// <summary>
    /// IK 解算器类型。
    /// </summary>
    public enum IKSolverKind
    {
        /// <summary>纯 FK，无解算。</summary>
        FK,

        /// <summary>通用链式 IK（逐关节旋转）。</summary>
        Chain,

        /// <summary>双骨骼 IK（上臂-前臂、大腿-小腿）。</summary>
        TwoBone,

        /// <summary>FABRIK 多关节链。</summary>
        Fabrik,

        /// <summary>极向量修正（肘/膝朝向）。</summary>
        Pole,

        /// <summary>瞄准 IK。</summary>
        Aim,

        /// <summary>脚部 IK（射线贴地 + 骨盆修正）。</summary>
        Foot,

        /// <summary>身体 IK（XPBD 多链协同）。</summary>
        Body,
    }

    /// <summary>
    /// IK 链定义：描述参与解算的骨骼区间与朝向基准。
    /// </summary>
    public sealed class IKChainDef
    {
        /// <summary>链名。</summary>
        public string Name;

        /// <summary>起始骨骼索引。</summary>
        public int StartBone;

        /// <summary>结束骨骼索引。</summary>
        public int EndBone;

        /// <summary>解算器类型。</summary>
        public IKSolverKind Solver = IKSolverKind.TwoBone;

        /// <summary>骨骼 LOD 层级（用于运行时剔除）。</summary>
        public AnimationBoneLodTier Tier = AnimationBoneLodTier.Core;

        /// <summary>是否必需（LOD 下不可剔除）。</summary>
        public bool Required;

        /// <summary>极向量（局部空间），用于固定肘/膝朝向。</summary>
        public AnimationVector PoleVector = AnimationVector.Forward;
    }

    /// <summary>
    /// IK 目标定义：目标点挂在链的末端，用于运行时外部写入。
    /// </summary>
    public sealed class IKGoalDef
    {
        /// <summary>目标哈希（供 <see cref="IIKGoalProvider"/> 匹配）。</summary>
        public int Hash;

        /// <summary>目标挂载的链索引。</summary>
        public int ChainIndex;

        /// <summary>权重 [0,1]。</summary>
        public double Weight = 1d;

        /// <summary>默认位置（骨骼局部空间）。</summary>
        public AnimationVector DefaultPosition;
    }

    /// <summary>
    /// IK Rig 定义：链集合 + 目标集合，由编辑器生成并在运行时只读。
    /// </summary>
    public sealed class IKRigDef
    {
        /// <summary>Rig 哈希。</summary>
        public int Hash;

        /// <summary>名称。</summary>
        public string Name;

        /// <summary>链列表。</summary>
        public readonly List<IKChainDef> Chains = new List<IKChainDef>();

        /// <summary>目标列表。</summary>
        public readonly List<IKGoalDef> Goals = new List<IKGoalDef>();

        /// <summary>
        /// 按哈希查找目标。
        /// </summary>
        public IKGoalDef GetGoal(int hash)
        {
            for (int i = 0; i < Goals.Count; i++)
            {
                if (Goals[i].Hash == hash)
                {
                    return Goals[i];
                }
            }

            return null;
        }
    }

    /// <summary>
    /// IK 目标提供者：由玩法层（交互、战斗、攀爬）在逻辑层写入目标位置。
    /// </summary>
    public interface IIKGoalProvider
    {
        /// <summary>
        /// 尝试获取目标世界位置与权重。
        /// </summary>
        /// <param name="goalHash">目标哈希。</param>
        /// <param name="worldPosition">世界位置。</param>
        /// <param name="weight">权重 [0,1]。</param>
        bool TryGetGoal(int goalHash, out AnimationVector worldPosition, out double weight);
    }
}
