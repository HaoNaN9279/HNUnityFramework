using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;

namespace HN.Framework.Unity.Level.View.Animation.Rig
{
    /// <summary>
    /// BodyIK 姿态写入 Job：由逻辑层/CPU 的 XPBD 求解给出各骨骼局部偏移，
    /// Job 只负责按权重写入 TransformStreamHandle（保持确定性、无内部迭代）。
    /// </summary>
    public struct BodyIKJob : IAnimationJob
    {
        /// <summary>受影响的骨骼句柄。</summary>
        public NativeArray<TransformStreamHandle> Bones;

        /// <summary>局部位置偏移（世界量按父级朝向近似）。</summary>
        public NativeArray<Vector3> PositionOffsets;

        /// <summary>局部旋转偏移（轴角 * 角度）。</summary>
        public NativeArray<Quaternion> RotationOffsets;

        /// <summary>每骨骼权重。</summary>
        public NativeArray<float> Weights;

        /// <inheritdoc />
        public void ProcessRootMotion(AnimationStream stream)
        {
        }

        /// <inheritdoc />
        public void ProcessAnimation(AnimationStream stream)
        {
            if (!Bones.IsCreated || Bones.Length == 0)
            {
                return;
            }

            int count = Bones.Length;
            for (int i = 0; i < count; i++)
            {
                float weight = Weights.IsCreated && i < Weights.Length ? Weights[i] : 0f;
                if (weight <= 0f)
                {
                    continue;
                }

                TransformStreamHandle handle = Bones[i];
                if (!handle.IsValid(stream))
                {
                    continue;
                }

                weight = Mathf.Clamp01(weight);

                if (PositionOffsets.IsCreated && i < PositionOffsets.Length)
                {
                    Vector3 offset = PositionOffsets[i];
                    if (offset.sqrMagnitude > 0f)
                    {
                        handle.SetLocalPosition(stream,
                            handle.GetLocalPosition(stream) + offset * weight);
                    }
                }

                if (RotationOffsets.IsCreated && i < RotationOffsets.Length)
                {
                    Quaternion offset = RotationOffsets[i];
                    if (offset != Quaternion.identity)
                    {
                        Quaternion rotation = handle.GetLocalRotation(stream);
                        handle.SetLocalRotation(stream,
                            Quaternion.Slerp(rotation, rotation * offset, weight));
                    }
                }
            }
        }
    }
}
