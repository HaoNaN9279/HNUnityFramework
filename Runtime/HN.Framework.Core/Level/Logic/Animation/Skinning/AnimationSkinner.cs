using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation.Additive;

namespace HN.Framework.Core.Level.Logic.Animation.Skinning
{
    /// <summary>
    /// 单根骨骼的蒙皮变换来源：绑定姿态 + 当前骨骼姿态（同一空间，通常为角色根空间）。
    /// </summary>
    public struct AnimationSkinBindData
    {
        /// <summary>绑定姿态平移。</summary>
        public AnimationVector BindTranslation;

        /// <summary>绑定姿态旋转。</summary>
        public AnimationQuaternion BindRotation;

        /// <summary>当前骨骼平移。</summary>
        public AnimationVector BoneTranslation;

        /// <summary>当前骨骼旋转。</summary>
        public AnimationQuaternion BoneRotation;
    }

    /// <summary>
    /// 蒙皮：LBS 与 DQ 两种实现，PSD 校正叠加在蒙皮之后（文档 05）。
    /// </summary>
    /// <remarks>
    /// 顶点影响使用 SoA 布局（<paramref name="boneIndices"/> + <paramref name="weights"/> 等长，按
    /// <paramref name="influenceStride"/> 步进），便于后续直接搬进 Job。
    /// </remarks>
    public static class AnimationSkinner
    {
        /// <summary>单顶点最大影响骨骼数。</summary>
        public const int MaxInfluences = 4;

        /// <summary>
        /// 由绑定姿态与当前骨骼姿态求蒙皮变换：<c>r = R_bone ⊗ R_bind⁻¹</c>，<c>t = T_bone − R(T_bind)</c>。
        /// </summary>
        public static void ComputeSkinTransforms(
            IReadOnlyList<AnimationSkinBindData> bones,
            AnimationQuaternion[] rotationOutput,
            AnimationVector[] translationOutput)
        {
            if (bones == null || rotationOutput == null || translationOutput == null)
            {
                return;
            }

            int count = Math.Min(bones.Count, Math.Min(rotationOutput.Length, translationOutput.Length));
            for (int i = 0; i < count; i++)
            {
                ComputeSkinTransform(bones[i], out AnimationQuaternion rotation, out AnimationVector translation);
                rotationOutput[i] = rotation;
                translationOutput[i] = translation;
            }
        }

        /// <summary>
        /// 单骨蒙皮变换。
        /// </summary>
        public static void ComputeSkinTransform(in AnimationSkinBindData bone, out AnimationQuaternion rotation, out AnimationVector translation)
        {
            rotation = AnimationQuaternion.Multiply(bone.BoneRotation, bone.BindRotation.Normalized.Conjugate).Normalized;
            translation = bone.BoneTranslation - AnimationQuaternion.Rotate(rotation, bone.BindTranslation);
        }

        /// <summary>
        /// 线性混合蒙皮（LBS）。法线只受旋转影响。
        /// </summary>
        public static void SkinLbs(
            AnimationVector[] restPositions,
            AnimationVector[] restNormals,
            int[] boneIndices,
            double[] weights,
            int influenceStride,
            AnimationQuaternion[] rotations,
            AnimationVector[] translations,
            AnimationVector[] positionOutput,
            AnimationVector[] normalOutput = null)
        {
            if (restPositions == null || positionOutput == null)
            {
                return;
            }

            int vertexCount = Math.Min(restPositions.Length, positionOutput.Length);
            for (int v = 0; v < vertexCount; v++)
            {
                AnimationVector position = restPositions[v];
                AnimationVector normal = restNormals != null && v < restNormals.Length ? restNormals[v] : AnimationVector.Zero;
                int start = v * influenceStride;

                AnimationVector accumulated = AnimationVector.Zero;
                AnimationVector accumulatedNormal = AnimationVector.Zero;
                double totalWeight = 0d;

                for (int i = 0; i < MaxInfluences && i < influenceStride; i++)
                {
                    int influence = start + i;
                    if (boneIndices == null || weights == null || influence >= boneIndices.Length || influence >= weights.Length)
                    {
                        break;
                    }

                    int bone = boneIndices[influence];
                    double weight = weights[influence];
                    if (bone < 0 || bone >= rotations.Length || bone >= translations.Length || weight <= 0d)
                    {
                        continue;
                    }

                    accumulated += (AnimationQuaternion.Rotate(rotations[bone], position) + translations[bone]) * weight;
                    if (restNormals != null)
                    {
                        accumulatedNormal += AnimationQuaternion.Rotate(rotations[bone], normal) * weight;
                    }

                    totalWeight += weight;
                }

                if (totalWeight <= 1e-9d)
                {
                    positionOutput[v] = position;
                    if (normalOutput != null && v < normalOutput.Length)
                    {
                        normalOutput[v] = normal;
                    }

                    continue;
                }

                positionOutput[v] = accumulated * (1d / totalWeight);
                if (normalOutput != null && v < normalOutput.Length)
                {
                    normalOutput[v] = accumulatedNormal.Normalized;
                }
            }
        }

        /// <summary>
        /// 对偶四元数蒙皮（DQ）。保持扭转下的体积，不支持缩放。
        /// </summary>
        public static void SkinDualQuaternion(
            AnimationVector[] restPositions,
            AnimationVector[] restNormals,
            int[] boneIndices,
            double[] weights,
            int influenceStride,
            AnimationQuaternion[] rotations,
            AnimationVector[] translations,
            AnimationVector[] positionOutput,
            AnimationVector[] normalOutput = null)
        {
            if (restPositions == null || positionOutput == null)
            {
                return;
            }

            int vertexCount = Math.Min(restPositions.Length, positionOutput.Length);
            for (int v = 0; v < vertexCount; v++)
            {
                int start = v * influenceStride;
                bool hasNormal = restNormals != null && v < restNormals.Length;

                if (!AnimationDualQuaternion.TryBlend(rotations, translations, boneIndices, weights, start, Math.Min(MaxInfluences, influenceStride), out AnimationDualQuaternion blend))
                {
                    positionOutput[v] = restPositions[v];
                    if (normalOutput != null && v < normalOutput.Length && hasNormal)
                    {
                        normalOutput[v] = restNormals[v];
                    }

                    continue;
                }

                positionOutput[v] = AnimationDualQuaternion.TransformPoint(blend, restPositions[v]);
                if (normalOutput != null && v < normalOutput.Length)
                {
                    normalOutput[v] = hasNormal ? AnimationQuaternion.Rotate(blend.Real, restNormals[v]).Normalized : AnimationVector.Zero;
                }
            }
        }

        /// <summary>
        /// 叠加 PSD 校正位移（在蒙皮结果之上，按权重缩放）。
        /// </summary>
        public static void ApplyCorrectiveDelta(AnimationVector[] positions, AnimationVector[] correctiveDeltas, double weight)
        {
            if (positions == null || correctiveDeltas == null || weight <= 0d)
            {
                return;
            }

            int count = Math.Min(positions.Length, correctiveDeltas.Length);
            for (int i = 0; i < count; i++)
            {
                positions[i] += correctiveDeltas[i] * weight;
            }
        }
    }
}
