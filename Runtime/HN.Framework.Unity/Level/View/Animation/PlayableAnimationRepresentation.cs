using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Unity.Level.View.Animation.Rig;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HN.Framework.Unity.Level.View.Animation
{
    /// <summary>
    /// 基于 PlayableGraph 的表现层实现：P1 图构建 → P2 Mixer 混合 → P3 双骨 IK 脚本节点 → P4 输出。
    /// </summary>
    /// <remarks>
    /// 图只在「结构变化」时重建（绑定表变化 / 首次快照），每帧只更新 mixer 输入权重、播放时间与 IK 目标，
    /// 避免逐帧分配 Playable。LOD 为 Culled 时用 <c>SetSpeed(0)</c> 冻结（文档 03 明确禁用 <c>Playable.Pause</c>）。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class PlayableAnimationRepresentation : AnimationRepresentation
    {
        [Serializable]
        public struct ClipBinding
        {
            [Tooltip("逻辑层状态名（与 AnimationStateDef.Name 一致）")]
            public string StateName;

            [Tooltip("对应的动画片段")]
            public AnimationClip Clip;
        }

        [Serializable]
        public struct TwoBoneChainBinding
        {
            [Tooltip("上段骨骼")]
            public Transform Upper;

            [Tooltip("下段骨骼")]
            public Transform Lower;

            [Tooltip("末端骨骼")]
            public Transform End;

            [Tooltip("IK 目标")]
            public Transform Target;

            [Tooltip("极向量目标（可选）")]
            public Transform Pole;

            [Range(0f, 1f)]
            public float Weight;
        }

        [SerializeField] private Animator _animator;
        [SerializeField] private ClipBinding[] _bindings = Array.Empty<ClipBinding>();
        [SerializeField] private TwoBoneChainBinding[] _ikChains = Array.Empty<TwoBoneChainBinding>();

        private readonly Dictionary<int, int> _clipIndexByHash = new Dictionary<int, int>();
        private readonly List<AnimationClipPlayable> _clipPlayables = new List<AnimationClipPlayable>();
        private readonly List<int> _usedInputs = new List<int>();

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimationScriptPlayable _ikPlayable;
        private TwoBoneIKJob _ikJob;
        private AnimationLodLevel _lod = AnimationLodLevel.Full;
        private bool _built;

        /// <summary>是否已完成图构建。</summary>
        public bool IsBuilt => _built;

        /// <summary>当前 PlayableGraph（未构建时无效）。</summary>
        public PlayableGraph Graph => _graph;

        /// <summary>mixer 输入数量。</summary>
        public int InputCount => _mixer.IsValid() ? _mixer.GetInputCount() : 0;

        /// <summary>动画器。</summary>
        public Animator Animator
        {
            get => _animator;
            set
            {
                _animator = value;
                Rebuild();
            }
        }

        /// <summary>读取某个 mixer 输入的当前权重。</summary>
        public float GetInputWeight(int input)
        {
            return _mixer.IsValid() && input >= 0 && input < _mixer.GetInputCount()
                ? _mixer.GetInputWeight(input)
                : 0f;
        }

        /// <summary>替换绑定表并重建图。</summary>
        public void SetBindings(ClipBinding[] bindings)
        {
            _bindings = bindings ?? Array.Empty<ClipBinding>();
            Rebuild();
        }

        /// <summary>替换 IK 链并重建图。</summary>
        public void SetIkChains(TwoBoneChainBinding[] chains)
        {
            _ikChains = chains ?? Array.Empty<TwoBoneChainBinding>();
            Rebuild();
        }

        private void Awake()
        {
            if (_animator == null)
            {
                _animator = GetComponent<Animator>();
            }
        }

        private void OnEnable()
        {
            TryBuild();
        }

        private void OnDisable()
        {
            DestroyGraph();
        }

        private void OnDestroy()
        {
            DestroyGraph();
        }

        /// <inheritdoc />
        public override void ApplySnapshot(AnimationStateSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            if (!TryBuild())
            {
                return;
            }

            _usedInputs.Clear();
            ApplyLayers(snapshot.Layers, snapshot.IsTransitioning);
            ApplyInputs(_usedInputs, snapshot);

            for (int i = 0; i < _mixer.GetInputCount(); i++)
            {
                if (_usedInputs.Contains(i))
                {
                    continue;
                }

                _mixer.SetInputWeight(i, 0f);
            }

            UpdateIkTargets();
        }

        /// <inheritdoc />
        public override void SetLod(AnimationLodLevel level)
        {
            _lod = level;
            if (_mixer.IsValid())
            {
                // 冻结而非 Pause：文档 03 明确禁用 Playable.Pause
                _mixer.SetSpeed(level == AnimationLodLevel.Culled ? 0f : 1f);
            }
        }

        /// <summary>按当前绑定重建 PlayableGraph。</summary>
        public void Rebuild()
        {
            DestroyGraph();
            TryBuild();
        }

        private void ApplyLayers(IReadOnlyList<AnimationLayerSnapshot> layers, bool transitioning)
        {
            for (int i = 0; i < layers.Count; i++)
            {
                AnimationLayerSnapshot layer = layers[i];
                if (layer.Weight <= 0f)
                {
                    continue;
                }

                int input = ResolveInput(layer.StateHash);
                if (input < 0)
                {
                    continue;
                }

                // Playable 输入权重不能为 0，否则该路被剔除后无法恢复（UUM-33944）
                _mixer.SetInputWeight(input, (float)System.Math.Max(0.0001d, System.Math.Min(1d, layer.Weight)));
                SetInputTime(input, layer.NormalizedTime);
                if (!_usedInputs.Contains(input))
                {
                    _usedInputs.Add(input);
                }
            }
        }

        private void ApplyInputs(List<int> usedInputs, AnimationStateSnapshot snapshot)
        {
            if (snapshot.Montages == null)
            {
                return;
            }

            for (int i = 0; i < snapshot.Montages.Count; i++)
            {
                AnimationMontageLayerSnapshot montage = snapshot.Montages[i];
                int input = ResolveInput(montage.MontageHash);
                if (input < 0 || montage.Weight <= 0d)
                {
                    continue;
                }

                _mixer.SetInputWeight(input, (float)System.Math.Max(0.0001d, System.Math.Min(1d, montage.Weight)));
                SetInputTime(input, montage.NormalizedTime);
                if (!usedInputs.Contains(input))
                {
                    usedInputs.Add(input);
                }
            }
        }

        private void SetInputTime(int input, double normalizedTime)
        {
            if (input < 0 || input >= _clipPlayables.Count)
            {
                return;
            }

            AnimationClipPlayable playable = _clipPlayables[input];
            if (!playable.IsValid())
            {
                return;
            }

            AnimationClip clip = playable.GetAnimationClip();
            if (clip == null)
            {
                return;
            }

            playable.SetTime((float)(Mathf.Clamp01((float)normalizedTime) * clip.length));
            playable.SetSpeed(_lod == AnimationLodLevel.Culled ? 0f : 1f);
        }

        private int ResolveInput(int stateHash)
        {
            return _clipIndexByHash.TryGetValue(stateHash, out int input) ? input : -1;
        }

        private bool TryBuild()
        {
            if (_built)
            {
                return true;
            }

            if (_animator == null)
            {
                _animator = GetComponent<Animator>();
            }

            if (_animator == null)
            {
                return false;
            }

            _clipIndexByHash.Clear();
            _clipPlayables.Clear();

            int count = 0;
            for (int i = 0; i < _bindings.Length; i++)
            {
                if (_bindings[i].Clip == null || string.IsNullOrEmpty(_bindings[i].StateName))
                {
                    continue;
                }

                count++;
            }

            _graph = PlayableGraph.Create("HN.Animation.Playable");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

            AnimationPlayableOutput output = AnimationPlayableOutput.Create(_graph, "Animation", _animator);
            _mixer = AnimationMixerPlayable.Create(_graph, Mathf.Max(1, count));

            int index = 0;
            for (int i = 0; i < _bindings.Length; i++)
            {
                ClipBinding binding = _bindings[i];
                if (binding.Clip == null || string.IsNullOrEmpty(binding.StateName))
                {
                    continue;
                }

                AnimationClipPlayable clipPlayable = AnimationClipPlayable.Create(_graph, binding.Clip);
                clipPlayable.SetApplyFootIK(false);
                _graph.Connect(clipPlayable, 0, _mixer, index);
                _mixer.SetInputWeight(index, 0f);
                _clipPlayables.Add(clipPlayable);
                _clipIndexByHash[AnimationHash.Compute(binding.StateName)] = index;
                index++;
            }

            Playable source = _mixer;
            if (count == 0)
            {
                // 没有任何片段时仍保留一个空输入，保证图结构合法
                _clipPlayables.Add(default);
            }

            if (TryBuildIkPlayable(ref source))
            {
                // 已把 IK 节点接在 mixer 之后
            }

            output.SetSourcePlayable(source);
            _graph.Play();
            _built = true;
            return true;
        }

        private bool TryBuildIkPlayable(ref Playable source)
        {
            int chainCount = 0;
            for (int i = 0; i < _ikChains.Length; i++)
            {
                TwoBoneChainBinding chain = _ikChains[i];
                if (chain.Upper != null && chain.Lower != null && chain.End != null)
                {
                    chainCount++;
                }
            }

            if (chainCount == 0)
            {
                return false;
            }

            _ikJob = new TwoBoneIKJob
            {
                Upper = new NativeArray<TransformStreamHandle>(chainCount, Allocator.Persistent),
                Lower = new NativeArray<TransformStreamHandle>(chainCount, Allocator.Persistent),
                End = new NativeArray<TransformStreamHandle>(chainCount, Allocator.Persistent),
                Targets = new NativeArray<Vector3>(chainCount, Allocator.Persistent),
                PoleTargets = new NativeArray<Vector3>(chainCount, Allocator.Persistent),
                Weights = new NativeArray<float>(chainCount, Allocator.Persistent),
            };

            int index = 0;
            for (int i = 0; i < _ikChains.Length; i++)
            {
                TwoBoneChainBinding chain = _ikChains[i];
                if (chain.Upper == null || chain.Lower == null || chain.End == null)
                {
                    continue;
                }

                _ikJob.Upper[index] = _animator.BindStreamTransform(chain.Upper);
                _ikJob.Lower[index] = _animator.BindStreamTransform(chain.Lower);
                _ikJob.End[index] = _animator.BindStreamTransform(chain.End);
                _ikJob.Targets[index] = chain.Target != null ? chain.Target.position : chain.End.position;
                _ikJob.PoleTargets[index] = chain.Pole != null ? chain.Pole.position : Vector3.up;
                _ikJob.Weights[index] = chain.Weight;
                index++;
            }

            _ikPlayable = AnimationScriptPlayable.Create(_graph, _ikJob, 1);
            _graph.Connect(_mixer, 0, _ikPlayable, 0);
            _ikPlayable.SetInputWeight(0, 1f);
            source = _ikPlayable;
            return true;
        }

        private void UpdateIkTargets()
        {
            if (!_ikPlayable.IsValid())
            {
                return;
            }

            int index = 0;
            for (int i = 0; i < _ikChains.Length; i++)
            {
                TwoBoneChainBinding chain = _ikChains[i];
                if (chain.Upper == null || chain.Lower == null || chain.End == null)
                {
                    continue;
                }

                _ikJob.Targets[index] = chain.Target != null ? chain.Target.position : chain.End.position;
                _ikJob.PoleTargets[index] = chain.Pole != null ? chain.Pole.position : Vector3.up;
                _ikJob.Weights[index] = chain.Weight;
                index++;
            }

            _ikPlayable.SetJobData(_ikJob);
        }

        private void DestroyGraph()
        {
            if (_graph.IsValid())
            {
                _graph.Destroy();
            }

            DisposeIkArrays();
            _built = false;
            _mixer = default;
            _ikPlayable = default;
            _clipPlayables.Clear();
            _clipIndexByHash.Clear();
        }

        private void DisposeIkArrays()
        {
            if (_ikJob.Upper.IsCreated)
            {
                _ikJob.Upper.Dispose();
            }

            if (_ikJob.Lower.IsCreated)
            {
                _ikJob.Lower.Dispose();
            }

            if (_ikJob.End.IsCreated)
            {
                _ikJob.End.Dispose();
            }

            if (_ikJob.Targets.IsCreated)
            {
                _ikJob.Targets.Dispose();
            }

            if (_ikJob.PoleTargets.IsCreated)
            {
                _ikJob.PoleTargets.Dispose();
            }

            if (_ikJob.Weights.IsCreated)
            {
                _ikJob.Weights.Dispose();
            }
        }
    }
}
