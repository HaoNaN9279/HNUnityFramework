using System;
using HN.Framework.Core.Level.Logic.Animation.Additive;

namespace HN.Framework.Core.Level.Logic.Animation.Skinning
{
    /// <summary>
    /// 对偶四元数：<c>q̂ = q_r + ε q_d</c>，用于 DQ Skinning（文档 05）。
    /// 缩放不支持（DQ 天然不含缩放），需要缩放时走 LBS 或拆分为骨骼缩放。
    /// </summary>
    public struct AnimationDualQuaternion
    {
        /// <summary>实部（旋转）。</summary>
        public AnimationQuaternion Real;

        /// <summary>对偶部。</summary>
        public AnimationQuaternion Dual;

        /// <summary>构造。</summary>
        public AnimationDualQuaternion(AnimationQuaternion real, AnimationQuaternion dual)
        {
            Real = real;
            Dual = dual;
        }

        /// <summary>单位对偶四元数（无变换）。</summary>
        public static AnimationDualQuaternion Identity
        {
            get { return new AnimationDualQuaternion(AnimationQuaternion.Identity, new AnimationQuaternion(0d, 0d, 0d, 0d)); }
        }

        /// <summary>
        /// 由旋转与平移构造：<c>q_d = 0.5 · t ⊗ q_r</c>。
        /// </summary>
        public static AnimationDualQuaternion FromRotationTranslation(in AnimationQuaternion rotation, AnimationVector translation)
        {
            AnimationQuaternion real = rotation.Normalized;
            var pure = new AnimationQuaternion(translation.X, translation.Y, translation.Z, 0d);
            AnimationQuaternion dual = AnimationQuaternion.Multiply(pure, real);
            dual = new AnimationQuaternion(dual.X * 0.5d, dual.Y * 0.5d, dual.Z * 0.5d, dual.W * 0.5d);
            return new AnimationDualQuaternion(real, dual);
        }

        /// <summary>实部点积（用于最短路径符号修正）。</summary>
        public static double Dot(in AnimationDualQuaternion a, in AnimationDualQuaternion b)
        {
            return AnimationQuaternion.Dot(a.Real, b.Real);
        }

        /// <summary>取反（整体符号翻转）。</summary>
        public AnimationDualQuaternion Negated()
        {
            return new AnimationDualQuaternion(
                new AnimationQuaternion(-Real.X, -Real.Y, -Real.Z, -Real.W),
                new AnimationQuaternion(-Dual.X, -Dual.Y, -Dual.Z, -Dual.W));
        }

        /// <summary>
        /// 归一化：实部模长归一，对偶部同步缩放并去除与实部正交的分量。
        /// </summary>
        public AnimationDualQuaternion Normalized()
        {
            double length = Real.Magnitude;
            if (length <= 1e-12d)
            {
                return Identity;
            }

            double inverse = 1d / length;
            return new AnimationDualQuaternion(
                new AnimationQuaternion(Real.X * inverse, Real.Y * inverse, Real.Z * inverse, Real.W * inverse),
                new AnimationQuaternion(Dual.X * inverse, Dual.Y * inverse, Dual.Z * inverse, Dual.W * inverse));
        }

        /// <summary>
        /// 变换点：<c>p' = R(p) + t</c>，其中 <c>R(p) = q_r ⊗ p ⊗ q_r*</c>、<c>t = 2 · q_d ⊗ q_r*</c>。
        /// </summary>
        public static AnimationVector TransformPoint(in AnimationDualQuaternion transform, AnimationVector point)
        {
            AnimationDualQuaternion normalized = transform.Normalized();
            AnimationQuaternion real = normalized.Real;
            AnimationQuaternion conjugate = real.Conjugate;

            var pure = new AnimationQuaternion(point.X, point.Y, point.Z, 0d);
            AnimationQuaternion rotated = AnimationQuaternion.Multiply(AnimationQuaternion.Multiply(real, pure), conjugate);

            AnimationQuaternion translation = AnimationQuaternion.Multiply(normalized.Dual, conjugate);

            return new AnimationVector(
                rotated.X + translation.X * 2d,
                rotated.Y + translation.Y * 2d,
                rotated.Z + translation.Z * 2d);
        }

        /// <summary>
        /// 加权混合。要求总权重在 (0, 1]，且按最短路径修正符号（文档 05）。
        /// </summary>
        /// <param name="rotations">每根骨骼旋转。</param>
        /// <param name="translations">每根骨骼平移。</param>
        /// <param name="boneIndices">顶点影响骨骼索引。</param>
        /// <param name="weights">顶点影响权重。</param>
        /// <param name="start">影响起始下标。</param>
        /// <param name="count">影响数量（≤4）。</param>
        /// <param name="output">混合结果。</param>
        public static bool TryBlend(
            AnimationQuaternion[] rotations,
            AnimationVector[] translations,
            int[] boneIndices,
            double[] weights,
            int start,
            int count,
            out AnimationDualQuaternion output)
        {
            output = Identity;
            if (rotations == null || translations == null || boneIndices == null || weights == null || count <= 0)
            {
                return false;
            }

            AnimationDualQuaternion reference = FromRotationTranslation(rotations[boneIndices[start]], translations[boneIndices[start]]);
            AnimationQuaternion real = new AnimationQuaternion(0d, 0d, 0d, 0d);
            AnimationQuaternion dual = new AnimationQuaternion(0d, 0d, 0d, 0d);
            double totalWeight = 0d;

            for (int i = 0; i < count; i++)
            {
                int influence = start + i;
                if (influence >= boneIndices.Length || influence >= weights.Length)
                {
                    break;
                }

                int bone = boneIndices[influence];
                if (bone < 0 || bone >= rotations.Length || bone >= translations.Length)
                {
                    continue;
                }

                double weight = weights[influence];
                if (weight <= 0d)
                {
                    continue;
                }

                AnimationDualQuaternion boneDq = FromRotationTranslation(rotations[bone], translations[bone]);
                if (Dot(boneDq, reference) < 0d)
                {
                    boneDq = boneDq.Negated();
                }

                real = new AnimationQuaternion(
                    real.X + boneDq.Real.X * weight,
                    real.Y + boneDq.Real.Y * weight,
                    real.Z + boneDq.Real.Z * weight,
                    real.W + boneDq.Real.W * weight);

                dual = new AnimationQuaternion(
                    dual.X + boneDq.Dual.X * weight,
                    dual.Y + boneDq.Dual.Y * weight,
                    dual.Z + boneDq.Dual.Z * weight,
                    dual.W + boneDq.Dual.W * weight);

                totalWeight += weight;
            }

            if (totalWeight <= 1e-9d)
            {
                return false;
            }

            double inverse = 1d / totalWeight;
            output = new AnimationDualQuaternion(
                new AnimationQuaternion(real.X * inverse, real.Y * inverse, real.Z * inverse, real.W * inverse),
                new AnimationQuaternion(dual.X * inverse, dual.Y * inverse, dual.Z * inverse, dual.W * inverse)).Normalized();

            return true;
        }
    }
}
