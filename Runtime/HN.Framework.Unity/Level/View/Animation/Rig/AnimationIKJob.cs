using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;

namespace HN.Framework.Unity.Level.View.Animation.Rig
{
    /// <summary>
    /// 双腿 Two-Bone IK Job（P3）。
    /// </summary>
    /// <remarks>
    /// 按文档 16/20：先用余弦定理求出中间关节的目标位置（保持骨骼长度），
    /// 再把大腿/小腿的旋转差应用到 Stream 句柄上。计算全部在 Stream 世界空间完成，
    /// 每骨骼权重线性插值到目标，权重为 0 时完全跳过以保证 LOD 剔除的开销。
    /// </remarks>
    public struct TwoBoneIKJob : IAnimationJob
    {
        /// <summary>根关节（大腿/上臂）句柄。</summary>
        public NativeArray<TransformStreamHandle> Upper;

        /// <summary>中间关节（膝盖/肘部）句柄。</summary>
        public NativeArray<TransformStreamHandle> Lower;

        /// <summary>末端关节（脚/手）句柄。</summary>
        public NativeArray<TransformStreamHandle> End;

        /// <summary>世界空间目标位置。</summary>
        public NativeArray<Vector3> Targets;

        /// <summary>世界空间极向量目标（用于确定弯曲平面）。</summary>
        public NativeArray<Vector3> PoleTargets;

        /// <summary>每链权重（0~1）。</summary>
        public NativeArray<float> Weights;

        /// <inheritdoc />
        public void ProcessRootMotion(AnimationStream stream)
        {
        }

        /// <inheritdoc />
        public void ProcessAnimation(AnimationStream stream)
        {
            int count = Upper.Length;
            for (int i = 0; i < count; i++)
            {
                float weight = Weights[i];
                if (weight <= 0f)
                {
                    continue;
                }

                TransformStreamHandle upper = Upper[i];
                TransformStreamHandle lower = Lower[i];
                TransformStreamHandle end = End[i];
                if (!upper.IsValid(stream) || !lower.IsValid(stream) || !end.IsValid(stream))
                {
                    continue;
                }

                Vector3 rootPos = upper.GetPosition(stream);
                Vector3 midPos = lower.GetPosition(stream);
                Vector3 endPos = end.GetPosition(stream);
                Vector3 target = Vector3.Lerp(endPos, Targets[i], Mathf.Clamp01(weight));

                float upperLength = Vector3.Distance(rootPos, midPos);
                float lowerLength = Vector3.Distance(midPos, endPos);
                if (upperLength <= 1e-5f || lowerLength <= 1e-5f)
                {
                    continue;
                }

                Vector3 toTarget = target - rootPos;
                float reach = toTarget.magnitude;
                if (reach <= 1e-5f)
                {
                    continue;
                }

                // 目标超出可达范围时夹紧，避免 NaN
                reach = Mathf.Min(reach, upperLength + lowerLength - 1e-4f);
                Vector3 toTargetDir = toTarget / toTarget.magnitude;

                float cosRoot = Mathf.Clamp(
                    (upperLength * upperLength + reach * reach - lowerLength * lowerLength) / (2f * upperLength * reach),
                    -1f,
                    1f);
                float sinRoot = Mathf.Sqrt(Mathf.Max(0f, 1f - cosRoot * cosRoot));

                // 弯曲平面：优先使用当前弯曲方向，退化时用极向量/上方向
                Vector3 bendDir = Vector3.ProjectOnPlane(midPos - rootPos, toTargetDir);
                if (bendDir.sqrMagnitude < 1e-6f && PoleTargets.Length > i)
                {
                    bendDir = Vector3.ProjectOnPlane(PoleTargets[i] - rootPos, toTargetDir);
                }

                if (bendDir.sqrMagnitude < 1e-6f)
                {
                    bendDir = Vector3.ProjectOnPlane(Vector3.up, toTargetDir);
                }

                if (bendDir.sqrMagnitude < 1e-6f)
                {
                    bendDir = Vector3.Cross(toTargetDir, Vector3.forward);
                }

                bendDir.Normalize();

                Vector3 newMid = rootPos + (toTargetDir * (upperLength * cosRoot)) + (bendDir * (upperLength * sinRoot));

                Quaternion upperDelta = Quaternion.FromToRotation(midPos - rootPos, newMid - rootPos);
                upper.SetRotation(stream, upperDelta * upper.GetRotation(stream));

                Quaternion lowerDelta = Quaternion.FromToRotation(endPos - midPos, target - newMid);
                lower.SetRotation(stream, lowerDelta * lower.GetRotation(stream));
            }
        }
    }
}
