using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation.Additive;

namespace HN.Framework.Core.Level.Logic.Animation.Rig
{
    /// <summary>
    /// 源链 → 目标链映射（文档 17：Chain Map）。
    /// </summary>
    public sealed class RetargetChainMap
    {
        /// <summary>源骨架的链索引。</summary>
        public int SourceChainIndex;

        /// <summary>目标骨架的链索引。</summary>
        public int TargetChainIndex;

        /// <summary>是否与骨架比例无关（仅传递旋转）。</summary>
        public bool RotationOnly;
    }

    /// <summary>
    /// 对位姿态（文档 17：Retarget Pose）：源/目标骨架共用的参考姿态。
    /// </summary>
    public sealed class RetargetPose
    {
        /// <summary>姿态名（编辑器标识）。</summary>
        public string Name = string.Empty;

        private readonly List<AnimationQuaternion> _rotations = new List<AnimationQuaternion>();

        /// <summary>骨骼本地旋转列表。</summary>
        public IReadOnlyList<AnimationQuaternion> Rotations => _rotations;

        /// <summary>骨骼数量。</summary>
        public int Count => _rotations.Count;

        /// <summary>追加一根骨骼的本地旋转。</summary>
        public void AddRotation(in AnimationQuaternion rotation)
        {
            _rotations.Add(rotation);
        }

        /// <summary>按下标写入（越界自动扩容到该下标）。</summary>
        public void SetRotation(int index, in AnimationQuaternion rotation)
        {
            if (index < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            while (_rotations.Count <= index)
            {
                _rotations.Add(AnimationQuaternion.Identity);
            }

            _rotations[index] = rotation;
        }

        /// <summary>取骨骼参考旋转，缺失时返回单位旋转。</summary>
        public AnimationQuaternion GetRotation(int index)
        {
            return index >= 0 && index < _rotations.Count ? _rotations[index] : AnimationQuaternion.Identity;
        }

        /// <summary>清空。</summary>
        public void Clear()
        {
            _rotations.Clear();
        }
    }

    /// <summary>
    /// IK Retargeter 定义（文档 17）：连接源/目标 IK Rig 与对位姿态。
    /// </summary>
    public sealed class IKRetargeterDef
    {
        /// <summary>哈希。</summary>
        public int Hash;

        /// <summary>名称。</summary>
        public string Name = string.Empty;

        /// <summary>源骨架 IK Rig（可为空，此时按骨骼下标直接映射）。</summary>
        public IKRigDef SourceRig;

        /// <summary>目标骨架 IK Rig（可为空）。</summary>
        public IKRigDef TargetRig;

        /// <summary>源对位姿态。</summary>
        public RetargetPose SourcePose = new RetargetPose();

        /// <summary>目标对位姿态。</summary>
        public RetargetPose TargetPose = new RetargetPose();

        /// <summary>链映射列表。</summary>
        public readonly List<RetargetChainMap> ChainMaps = new List<RetargetChainMap>();

        /// <summary>追加一条链映射并返回索引。</summary>
        public int AddChainMap(int sourceChainIndex, int targetChainIndex, bool rotationOnly = false)
        {
            ChainMaps.Add(new RetargetChainMap
            {
                SourceChainIndex = sourceChainIndex,
                TargetChainIndex = targetChainIndex,
                RotationOnly = rotationOnly,
            });

            return ChainMaps.Count - 1;
        }
    }

    /// <summary>
    /// 运行时重定向（文档 17：V4 运行时为辅）：按对位姿态把源姿态旋转差传递到目标骨架，
    /// 目标骨骼长度取目标骨架自身数据，从而保留比例特征。
    /// </summary>
    public static class AnimationRetargeter
    {
        /// <summary>
        /// 传递单条链的旋转：<c>delta = conj(refSrc[i]) ⊗ src[i]</c>，<c>target[i] = refTgt[i] ⊗ delta</c>。
        /// </summary>
        /// <param name="sourceRotations">源当前本地旋转。</param>
        /// <param name="sourcePose">源对位姿态（参考旋转）。</param>
        /// <param name="targetPose">目标对位姿态（参考旋转）。</param>
        /// <param name="targetRotations">目标输出缓冲，长度决定传递的骨骼数。</param>
        /// <param name="sourceBoneStart">源对位姿态中该链首骨的下标。</param>
        /// <param name="targetBoneStart">目标对位姿态中该链首骨的下标。</param>
        /// <returns>是否至少传递了一根骨骼。</returns>
        public static bool TransferChainRotations(IReadOnlyList<AnimationQuaternion> sourceRotations,
            RetargetPose sourcePose, RetargetPose targetPose, AnimationQuaternion[] targetRotations,
            int sourceBoneStart = 0, int targetBoneStart = 0)
        {
            if (sourceRotations == null || sourcePose == null || targetPose == null || targetRotations == null)
            {
                return false;
            }

            int count = Math.Min(targetRotations.Length, sourceRotations.Count);
            for (int i = 0; i < count; i++)
            {
                AnimationQuaternion reference = sourcePose.GetRotation(sourceBoneStart + i);
                AnimationQuaternion delta = AnimationQuaternion.Multiply(reference.Conjugate.Normalized,
                    sourceRotations[i].Normalized);
                targetRotations[i] = AnimationQuaternion.Multiply(targetPose.GetRotation(targetBoneStart + i), delta)
                    .Normalized;
            }

            return count > 0;
        }

        /// <summary>
        /// 由沿链本地偏移与旋转累积世界位置：<c>p[i] = p[i-1] + rotate(r[i], offset[i])</c>。
        /// 偏移来自目标骨架，因此骨骼长度按目标骨架比例保留。
        /// </summary>
        /// <param name="rootPosition">链根世界位置。</param>
        /// <param name="localOffsets">每根骨骼在父空间下的偏移（索引 0 表示根骨到第二根骨的偏移）。</param>
        /// <param name="rotations">每根骨骼的世界旋转（累积结果）。</param>
        /// <param name="outputPositions">输出位置缓冲。</param>
        /// <returns>写入的骨骼数。</returns>
        public static int ComputeChainPositions(in AnimationVector rootPosition,
            IReadOnlyList<AnimationVector> localOffsets, Func<int, AnimationQuaternion> rotationAt,
            AnimationVector[] outputPositions)
        {
            if (localOffsets == null || rotationAt == null || outputPositions == null)
            {
                return 0;
            }

            int count = Math.Min(outputPositions.Length, localOffsets.Count + 1);
            if (count <= 0)
            {
                return 0;
            }

            outputPositions[0] = rootPosition;
            for (int i = 1; i < count; i++)
            {
                AnimationVector offset = AnimationQuaternion.Rotate(rotationAt(i - 1), localOffsets[i - 1]);
                outputPositions[i] = outputPositions[i - 1] + offset;
            }

            return count;
        }

        /// <summary>
        /// 按 Chain Map 把源姿态重定向到目标姿态（逐链逐骨骼传递旋转差，目标骨骼长度由目标骨架决定）。
        /// </summary>
        /// <param name="def">Retargeter 定义。</param>
        /// <param name="sourceChains">源链旋转（下标 = 源链索引）。</param>
        /// <param name="targetChains">目标链旋转缓冲（下标 = 目标链索引）。</param>
        /// <returns>是否至少重定向了一条链。</returns>
        public static bool Retarget(IKRetargeterDef def, IReadOnlyList<AnimationQuaternion[]> sourceChains,
            IReadOnlyList<AnimationQuaternion[]> targetChains)
        {
            if (def == null || sourceChains == null || targetChains == null || def.ChainMaps.Count == 0)
            {
                return false;
            }

            bool any = false;
            for (int i = 0; i < def.ChainMaps.Count; i++)
            {
                RetargetChainMap map = def.ChainMaps[i];
                if (map.SourceChainIndex < 0 || map.SourceChainIndex >= sourceChains.Count ||
                    map.TargetChainIndex < 0 || map.TargetChainIndex >= targetChains.Count)
                {
                    continue;
                }

                AnimationQuaternion[] source = sourceChains[map.SourceChainIndex];
                AnimationQuaternion[] target = targetChains[map.TargetChainIndex];
                if (source == null || target == null)
                {
                    continue;
                }

                any |= TransferChainRotations(source, def.SourcePose, def.TargetPose, target);
            }

            return any;
        }
    }
}
