using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using UnityEngine;

namespace HN.Framework.Unity.Level.View.Animation
{
    /// <summary>
    /// 基于 <see cref="Animator"/> 的动画表现层代表（P1~P4）。
    /// </summary>
    /// <remarks>
    /// 逻辑层驱动时间：非过渡帧每帧 <see cref="Animator.Play(int,int,float)"/> 写入归一化时间，
    /// 并把 <see cref="Animator.speed"/> 设为 0（文档 03：禁用 Pause()，改用 SetSpeed(0)）；
    /// 过渡帧交由 Animator 自身的 CrossFade 完成混合，此时恢复 speed 以让混合正常推进。
    /// </remarks>
    public sealed class AnimatorAnimationRepresentation : AnimationRepresentation
    {
        /// <summary>逻辑状态哈希到 Animator 状态名的绑定。</summary>
        [Serializable]
        public struct StateBinding
        {
            /// <summary>Animator 中的状态名。</summary>
            public string StateName;

            /// <summary>逻辑层哈希（由 <see cref="AnimationHash.Compute"/> 生成，序列化后自动填充）。</summary>
            [HideInInspector]
            public int LogicHash;
        }

        private const int BaseLayer = 0;
        private const int UpperBodyLayer = 1;
        private const int AdditiveLayer = 2;
        private const int FullBodyLayer = 3;

        [SerializeField]
        [Tooltip("目标 Animator，为空时自动从当前节点获取。")]
        private Animator _animator;

        [SerializeField]
        [Tooltip("逻辑状态/Montage 哈希与 Animator 状态名的绑定表。")]
        private StateBinding[] _bindings = new StateBinding[0];

        private readonly Dictionary<int, int> _nameHashByLogicHash = new Dictionary<int, int>();
        private static readonly List<int> MontageKeys = new List<int>(4);

        private bool _transitioning;
        private int _lastTargetState;

        /// <summary>目标 Animator。</summary>
        public Animator Animator
        {
            get { return _animator; }
        }

        /// <inheritdoc />
        public override void ApplySnapshot(AnimationStateSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            if (_animator == null)
            {
                _animator = GetComponent<Animator>();
            }

            if (_animator == null || !_animator.isActiveAndEnabled || _animator.runtimeAnimatorController == null)
            {
                return;
            }

            EnsureBindingCache();

            if (snapshot.DominantStateHash == AnimationHash.Empty)
            {
                return;
            }

            int stateNameHash = ResolveNameHash(snapshot.DominantStateHash);
            if (stateNameHash == 0)
            {
                return;
            }

            if (snapshot.IsTransitioning)
            {
                if (!_transitioning || _lastTargetState != snapshot.DominantStateHash)
                {
                    float duration = (float)Math.Max(0d, snapshot.TransitionDuration);
                    _animator.CrossFadeInFixedTime(stateNameHash, duration, BaseLayer, (float)snapshot.NormalizedTime);
                    _lastTargetState = snapshot.DominantStateHash;
                }

                _transitioning = true;
                _animator.speed = (float)snapshot.Speed;
            }
            else
            {
                _transitioning = false;
                _lastTargetState = AnimationHash.Empty;
                _animator.speed = 0f;
                _animator.Play(stateNameHash, BaseLayer, (float)snapshot.NormalizedTime);
            }

            ApplyLayers(snapshot);
        }

        /// <inheritdoc />
        public override void SetLod(AnimationLodLevel level)
        {
            if (_animator == null)
            {
                return;
            }

            // L3 完全停更：冻结到 0 速度而不是 Pause()，避免 Playable 状态残留
            if (level == AnimationLodLevel.Culled)
            {
                _animator.speed = 0f;
            }
        }

        private void ApplyLayers(AnimationStateSnapshot snapshot)
        {
            int layers = snapshot.Layers.Count;
            for (int i = 1; i < layers; i++)
            {
                AnimationLayerSnapshot layer = snapshot.Layers[i];
                if (layer.BlendMode != AnimationLayerBlendMode.Override)
                {
                    continue;
                }

                int nameHash = ResolveNameHash(layer.StateHash);
                if (nameHash == 0 || _animator.layerCount <= BaseLayer + 1)
                {
                    continue;
                }

                _animator.Play(nameHash, UpperBodyLayer, (float)layer.NormalizedTime);
                _animator.SetLayerWeight(UpperBodyLayer, (float)layer.Weight);
            }

            MontageKeys.Clear();
            for (int i = 0; i < snapshot.Montages.Count; i++)
            {
                AnimationMontageLayerSnapshot montage = snapshot.Montages[i];
                int nameHash = ResolveNameHash(montage.MontageHash);
                if (nameHash == 0)
                {
                    continue;
                }

                int layer = ResolveMontageLayer(montage.Slot);
                if (_animator.layerCount <= layer)
                {
                    continue;
                }

                _animator.Play(nameHash, layer, (float)montage.NormalizedTime);
                _animator.SetLayerWeight(layer, (float)montage.Weight);
                MontageKeys.Add(layer);
            }

            for (int layer = UpperBodyLayer; layer < _animator.layerCount; layer++)
            {
                if (MontageKeys.Contains(layer))
                {
                    continue;
                }

                if (_animator.GetLayerWeight(layer) > 0f)
                {
                    _animator.SetLayerWeight(layer, 0f);
                }
            }
        }

        private static int ResolveMontageLayer(AnimationMontageSlot slot)
        {
            switch (slot)
            {
                case AnimationMontageSlot.UpperBody:
                    return UpperBodyLayer;
                case AnimationMontageSlot.Additive:
                    return AdditiveLayer;
                default:
                    return FullBodyLayer;
            }
        }

        private int ResolveNameHash(int logicHash)
        {
            int nameHash;
            return _nameHashByLogicHash.TryGetValue(logicHash, out nameHash) ? nameHash : 0;
        }

        private void EnsureBindingCache()
        {
            if (_nameHashByLogicHash.Count == _bindings.Length && _bindings.Length > 0)
            {
                return;
            }

            _nameHashByLogicHash.Clear();
            for (int i = 0; i < _bindings.Length; i++)
            {
                StateBinding binding = _bindings[i];
                if (string.IsNullOrEmpty(binding.StateName))
                {
                    continue;
                }

                _bindings[i].LogicHash = AnimationHash.Compute(binding.StateName);
                _nameHashByLogicHash[_bindings[i].LogicHash] = Animator.StringToHash(binding.StateName);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            for (int i = 0; i < _bindings.Length; i++)
            {
                if (!string.IsNullOrEmpty(_bindings[i].StateName))
                {
                    _bindings[i].LogicHash = AnimationHash.Compute(_bindings[i].StateName);
                }
            }

            _nameHashByLogicHash.Clear();
        }
#endif
    }
}
