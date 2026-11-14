using System;
using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Additive
{
    /// <summary>
    /// Additive 参考姿态来源。
    /// </summary>
    public enum AnimationAdditiveReferenceType
    {
        /// <summary>绑定姿态（默认）。</summary>
        BindPose = 0,

        /// <summary>片段中的某一帧。</summary>
        Frame = 1,
    }

    /// <summary>
    /// Additive 片段定义。
    /// </summary>
    public sealed class AnimationAdditiveClipDef
    {
        /// <summary>片段哈希。</summary>
        public int Hash;

        /// <summary>片段名称。</summary>
        public string Name;

        /// <summary>承载姿态的动画片段哈希。</summary>
        public int ClipHash;

        /// <summary>参考姿态来源。</summary>
        public AnimationAdditiveReferenceType ReferenceType = AnimationAdditiveReferenceType.BindPose;

        /// <summary>参考帧归一化时间（<see cref="ReferenceType"/> 为 <c>Frame</c> 时有效）。</summary>
        public double ReferenceFrame;
    }

    /// <summary>
    /// Additive 层定义（数据侧配置）。
    /// </summary>
    public sealed class AnimationAdditiveLayerDef
    {
        /// <summary>层哈希。</summary>
        public int Hash;

        /// <summary>Additive 片段哈希。</summary>
        public int AdditiveClipHash;

        /// <summary>初始权重。</summary>
        public double Weight;

        /// <summary>骨骼遮罩 Id，0 表示全身。</summary>
        public int MaskId;
    }

    /// <summary>
    /// Additive 姿态混合数学（文档 12）。
    /// </summary>
    public static class AnimationAdditiveMath
    {
        /// <summary>层数上限。</summary>
        public const int MaxLayers = 4;

        /// <summary>
        /// 位置：<c>p = p_base + w * (p_add - p_ref)</c>。
        /// </summary>
        public static AnimationVector ApplyPosition(AnimationVector basePosition, AnimationVector referencePosition, AnimationVector additivePosition, double weight)
        {
            return basePosition + (additivePosition - referencePosition) * weight;
        }

        /// <summary>
        /// 旋转：<c>q = q_base ⊗ slerp(identity, q_ref⁻¹ ⊗ q_add, w)</c>。
        /// </summary>
        public static AnimationQuaternion ApplyRotation(in AnimationQuaternion baseRotation, in AnimationQuaternion referenceRotation, in AnimationQuaternion additiveRotation, double weight)
        {
            AnimationQuaternion delta = AnimationQuaternion.Multiply(referenceRotation.Normalized.Conjugate, additiveRotation.Normalized);
            AnimationQuaternion blended = AnimationQuaternion.Slerp(AnimationQuaternion.Identity, delta, weight);
            return AnimationQuaternion.Multiply(baseRotation, blended).Normalized;
        }

        /// <summary>
        /// 缩放：<c>s = s_base · lerp(1, s_add / s_ref, w)</c>。
        /// </summary>
        public static AnimationVector ApplyScale(AnimationVector baseScale, AnimationVector referenceScale, AnimationVector additiveScale, double weight)
        {
            return new AnimationVector(
                baseScale.X * LerpRatio(referenceScale.X, additiveScale.X, weight),
                baseScale.Y * LerpRatio(referenceScale.Y, additiveScale.Y, weight),
                baseScale.Z * LerpRatio(referenceScale.Z, additiveScale.Z, weight));
        }

        private static double LerpRatio(double reference, double additive, double weight)
        {
            double ratio = Math.Abs(reference) < 1e-9d ? 1d : additive / reference;
            return 1d + (ratio - 1d) * weight;
        }
    }

    /// <summary>
    /// 实例上的 Additive 层运行时集合（上限 4 层，文档 12）。
    /// </summary>
    public sealed class AnimationAdditiveLayers
    {
        private readonly List<AnimationAdditiveLayerSnapshot> _layers = new List<AnimationAdditiveLayerSnapshot>(AnimationAdditiveMath.MaxLayers);

        /// <summary>层数。</summary>
        public int Count
        {
            get { return _layers.Count; }
        }

        /// <summary>
        /// 添加或更新一层。
        /// </summary>
        /// <returns>已存在则更新并返回 <c>true</c>；层数已满且为新层返回 <c>false</c>。</returns>
        public bool Set(int additiveClipHash, double weight, int maskId = 0)
        {
            for (int i = 0; i < _layers.Count; i++)
            {
                AnimationAdditiveLayerSnapshot existing = _layers[i];
                if (existing.ClipHash != additiveClipHash)
                {
                    continue;
                }

                existing.Weight = ClampWeight(weight);
                existing.MaskId = maskId;
                _layers[i] = existing;
                return true;
            }

            if (_layers.Count >= AnimationAdditiveMath.MaxLayers)
            {
                return false;
            }

            _layers.Add(new AnimationAdditiveLayerSnapshot
            {
                ClipHash = additiveClipHash,
                Weight = ClampWeight(weight),
                MaskId = maskId,
            });

            return true;
        }

        /// <summary>
        /// 移除指定层。
        /// </summary>
        public bool Remove(int additiveClipHash)
        {
            for (int i = 0; i < _layers.Count; i++)
            {
                if (_layers[i].ClipHash == additiveClipHash)
                {
                    _layers.RemoveAt(i);
                    return true;
                }
            }

            return false;
        }

        /// <summary>清空所有层。</summary>
        public void Clear()
        {
            _layers.Clear();
        }

        /// <summary>
        /// 拷贝到快照列表。
        /// </summary>
        public void CopyTo(List<AnimationAdditiveLayerSnapshot> destination)
        {
            if (destination == null)
            {
                return;
            }

            destination.Clear();
            for (int i = 0; i < _layers.Count; i++)
            {
                destination.Add(_layers[i]);
            }
        }

        private static double ClampWeight(double weight)
        {
            if (weight < 0d)
            {
                return 0d;
            }

            return weight > 1d ? 1d : weight;
        }
    }
}
