using System;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Warping;
using UnityEngine;

namespace HN.Framework.Unity.Level.View.Animation.Warping
{
    /// <summary>
    /// 场景侧运动扭曲目标提供者（文档 14）：把场景锚点暴露给逻辑层的 <see cref="IWarpTargetProvider"/>。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AnimationWarpTargetProvider : MonoBehaviour, IAnimationWarpTargetProvider
    {
        /// <summary>目标锚点。</summary>
        [Serializable]
        public struct TargetEntry
        {
            /// <summary>目标名（同时用于计算哈希）。</summary>
            public string Name;

            /// <summary>场景锚点。</summary>
            public Transform Anchor;
        }

        [SerializeField] private TargetEntry[] _targets = Array.Empty<TargetEntry>();

        private int[] _hashes;

        /// <summary>目标数量。</summary>
        public int TargetCount => _targets?.Length ?? 0;

        /// <summary>获取或设置目标列表。</summary>
        public TargetEntry[] Targets
        {
            get => _targets;
            set
            {
                _targets = value ?? Array.Empty<TargetEntry>();
                _hashes = null;
            }
        }

        private void Awake()
        {
            BuildHashes();
        }

        private void OnValidate()
        {
            _hashes = null;
        }

        /// <summary>按名字求哈希。</summary>
        public static int HashOf(string name)
        {
            return AnimationHash.Compute(name);
        }

        private void BuildHashes()
        {
            int count = TargetCount;
            if (_hashes != null && _hashes.Length == count)
            {
                return;
            }

            _hashes = new int[count];
            for (int i = 0; i < count; i++)
            {
                _hashes[i] = HashOf(_targets[i].Name);
            }
        }

        /// <summary>注册一个运行时目标。</summary>
        public void SetTarget(string name, Transform anchor, int index = -1)
        {
            BuildHashes();
            if (index >= 0 && index < TargetCount)
            {
                TargetEntry entry = _targets[index];
                entry.Name = name;
                entry.Anchor = anchor;
                _targets[index] = entry;
                _hashes[index] = HashOf(name);
                return;
            }

            var list = new TargetEntry[TargetCount + 1];
            Array.Copy(_targets, list, TargetCount);
            list[TargetCount] = new TargetEntry { Name = name, Anchor = anchor };
            Targets = list;
            BuildHashes();
        }

        /// <inheritdoc />
        public bool TryGetWarpTarget(int targetHash, out AnimationWarpTarget target)
        {
            BuildHashes();
            for (int i = 0; i < _hashes.Length; i++)
            {
                if (_hashes[i] != targetHash || _targets[i].Anchor == null)
                {
                    continue;
                }

                Transform anchor = _targets[i].Anchor;
                Vector3 forward = anchor.forward;
                double facing = System.Math.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                target = AnimationWarpTarget.Create(ToAnimationVector(anchor.position), facing);
                return true;
            }

            target = default;
            return false;
        }

        private static AnimationVector ToAnimationVector(Vector3 value)
        {
            return new AnimationVector(value.x, value.y, value.z);
        }
    }
}
