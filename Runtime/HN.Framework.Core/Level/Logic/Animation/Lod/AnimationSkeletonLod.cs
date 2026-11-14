using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Lod
{
    /// <summary>
    /// 骨骼 LOD：按档位剔除末端骨骼，减少蒙皮与混合开销。
    /// </summary>
    /// <remarks>
    /// Tier 划分（文档 04）：T0 核心（root/hips/spine/head/四肢主链）、
    /// T1 次末端（手/脚/上臂）、T2 末端（手指/脚趾/尾巴/飘带/面部）。
    /// L1 剔 T2，L2 剔 T1+T2，L3 全剔。被剔骨骼冻结在上一帧姿态。
    /// </remarks>
    public sealed class AnimationSkeletonLod
    {
        private readonly AnimationBoneLodTier[] _tiers;
        private readonly bool[] _required;

        /// <summary>骨骼数量。</summary>
        public int BoneCount
        {
            get { return _tiers.Length; }
        }

        /// <summary>
        /// 构造骨骼 LOD 配置。
        /// </summary>
        /// <param name="tiers">每根骨骼的层级。</param>
        /// <param name="required">每根骨骼是否为必需（IK Goal、武器挂点等不可剔除）。可为 null。</param>
        public AnimationSkeletonLod(AnimationBoneLodTier[] tiers, bool[] required = null)
        {
            _tiers = tiers ?? new AnimationBoneLodTier[0];
            _required = required;

            if (_required != null && _required.Length != _tiers.Length)
            {
                _required = null;
            }
        }

        /// <summary>
        /// 判断指定骨骼在该档位下是否参与计算。
        /// </summary>
        /// <param name="boneIndex">骨骼索引。</param>
        /// <param name="level">LOD 档位。</param>
        public bool IsBoneEnabled(int boneIndex, AnimationLodLevel level)
        {
            if (boneIndex < 0 || boneIndex >= _tiers.Length)
            {
                return false;
            }

            if (level == AnimationLodLevel.Full)
            {
                return true;
            }

            if (_required != null && _required[boneIndex])
            {
                return true;
            }

            AnimationBoneLodTier tier = _tiers[boneIndex];
            if (level == AnimationLodLevel.Reduced)
            {
                return tier != AnimationBoneLodTier.Terminal;
            }

            return tier == AnimationBoneLodTier.Core;
        }

        /// <summary>
        /// 计算该档位下需要禁用的骨骼索引列表（复用传入列表，避免每帧分配）。
        /// </summary>
        public void CollectDisabledBones(AnimationLodLevel level, List<int> output)
        {
            if (output == null)
            {
                return;
            }

            output.Clear();
            if (level == AnimationLodLevel.Full)
            {
                return;
            }

            for (int i = 0; i < _tiers.Length; i++)
            {
                if (!IsBoneEnabled(i, level))
                {
                    output.Add(i);
                }
            }
        }

        /// <summary>
        /// 该档位下启用的骨骼数量。
        /// </summary>
        public int CountEnabledBones(AnimationLodLevel level)
        {
            int count = 0;
            for (int i = 0; i < _tiers.Length; i++)
            {
                if (IsBoneEnabled(i, level))
                {
                    count++;
                }
            }

            return count;
        }
    }
}
