using HN.Framework.Core.Level.Logic.Animation;
using UnityEngine;

namespace HN.Framework.Unity.Level.View.Animation
{
    /// <summary>
    /// 动画表现层代表（P1 入口）。
    /// </summary>
    /// <remarks>
    /// 逻辑层每个 Tick 产出一份 <see cref="AnimationStateSnapshot"/>，
    /// 表现层只消费快照，不参与状态决策，从而保证逻辑确定性不受渲染帧率影响。
    /// </remarks>
    public abstract class AnimationRepresentation : MonoBehaviour
    {
        /// <summary>
        /// 应用逻辑层快照。
        /// </summary>
        /// <param name="snapshot">逻辑层输出的动画状态快照。</param>
        public abstract void ApplySnapshot(AnimationStateSnapshot snapshot);

        /// <summary>
        /// 切换 LOD 档位（P5）。
        /// </summary>
        /// <param name="level">目标档位。</param>
        public virtual void SetLod(AnimationLodLevel level)
        {
        }
    }
}
