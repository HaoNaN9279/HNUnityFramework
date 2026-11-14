using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Lod;
using UnityEngine;

namespace HN.Framework.Unity.Level.View.Animation.Lod
{
    /// <summary>
    /// 按 LOD 档位裁剪蒙皮骨骼（文档 04：T1 次末端 / T2 末端分级剔除）。
    /// </summary>
    /// <remarks>
    /// 剔除不改变顶点权重结构，而是把被剔除骨骼重定向到最近的可见祖先骨骼，
    /// 使这部分顶点跟随父骨运动（避免塌陷到原点），并在恢复档位时还原原始骨骼数组。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class AnimationSkeletonLodApplier : MonoBehaviour
    {
        [SerializeField] private SkinnedMeshRenderer _renderer;

        [Tooltip("每根骨骼的分级，顺序与 renderer.bones 一致")]
        [SerializeField] private AnimationBoneLodTier[] _tiers = System.Array.Empty<AnimationBoneLodTier>();

        [Tooltip("必须始终保留的骨骼（IK 目标、武器挂点等）")]
        [SerializeField] private bool[] _required = System.Array.Empty<bool>();

        private Transform[] _originalBones;
        private Transform[] _mappedBones;
        private AnimationSkeletonLod _skeletonLod;
        private AnimationLodLevel _level = AnimationLodLevel.Full;
        private bool _ready;

        /// <summary>蒙皮渲染器。</summary>
        public SkinnedMeshRenderer Renderer => _renderer;

        /// <summary>当前档位。</summary>
        public AnimationLodLevel Level => _level;

        /// <summary>是否已完成初始化。</summary>
        public bool IsReady => _ready;

        /// <summary>设置分级数据（运行时注入）。</summary>
        public void Configure(SkinnedMeshRenderer renderer, AnimationBoneLodTier[] tiers, bool[] required)
        {
            _renderer = renderer;
            _tiers = tiers ?? System.Array.Empty<AnimationBoneLodTier>();
            _required = required ?? System.Array.Empty<bool>();
            _ready = false;
            _skeletonLod = null;
            ApplyLevel();
        }

        /// <summary>应用 LOD 档位。</summary>
        public void SetLod(AnimationLodLevel level)
        {
            _level = level;
            ApplyLevel();
        }

        private void Awake()
        {
            if (_renderer == null)
            {
                _renderer = GetComponent<SkinnedMeshRenderer>();
            }
        }

        private void ApplyLevel()
        {
            if (_renderer == null)
            {
                return;
            }

            if (!EnsureInitialized())
            {
                return;
            }

            if (_level == AnimationLodLevel.Full)
            {
                _renderer.bones = _originalBones;
                return;
            }

            for (int i = 0; i < _originalBones.Length; i++)
            {
                _mappedBones[i] = _skeletonLod.IsBoneEnabled(i, _level)
                    ? _originalBones[i]
                    : ResolveVisibleAncestor(i);
            }

            _renderer.bones = _mappedBones;
        }

        private Transform ResolveVisibleAncestor(int boneIndex)
        {
            Transform current = _originalBones[boneIndex];
            int guard = 0;
            while (current != null && guard++ < 32)
            {
                int index = IndexOfBone(current);
                if (index >= 0 && _skeletonLod.IsBoneEnabled(index, _level))
                {
                    return current;
                }

                current = current.parent;
            }

            // 找不到可见祖先时退化为骨骼自身
            return _originalBones[boneIndex];
        }

        private int IndexOfBone(Transform bone)
        {
            for (int i = 0; i < _originalBones.Length; i++)
            {
                if (_originalBones[i] == bone)
                {
                    return i;
                }
            }

            return -1;
        }

        private bool EnsureInitialized()
        {
            if (_ready)
            {
                return true;
            }

            if (_renderer == null)
            {
                return false;
            }

            int boneCount = _renderer.bones.Length;
            if (boneCount == 0 || _tiers.Length != boneCount)
            {
                return false;
            }

            _originalBones = _renderer.bones;
            _mappedBones = new Transform[boneCount];
            System.Array.Copy(_originalBones, _mappedBones, boneCount);

            bool[] required = _required;
            if (required == null || required.Length != boneCount)
            {
                required = new bool[boneCount];
            }

            _skeletonLod = new AnimationSkeletonLod(_tiers, required);
            _ready = true;
            return true;
        }
    }
}
