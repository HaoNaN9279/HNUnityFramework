using System.Collections.Generic;
using HN.Framework.Core.Driver.Common;
using HN.Framework.Core.Level.Logic.Animation.Lod;

namespace HN.Framework.Core.Level.Logic.Animation
{
    /// <summary>
    /// 同步组相位来源：由系统实现，供实例在切换状态时查询同组 Leader 的当前相位。
    /// </summary>
    public interface IAnimationSyncPhaseSource
    {
        /// <summary>
        /// 尝试获取指定状态当前的归一化时间。
        /// </summary>
        /// <param name="stateHash">状态哈希。</param>
        /// <param name="phase">归一化时间。</param>
        /// <returns>存在该状态的实例时返回 <c>true</c>。</returns>
        bool TryGetPhase(int stateHash, out double phase);
    }

    /// <summary>
    /// 动画逻辑系统：管理所有 <see cref="AnimationLogicInstance"/> 的注册与调度。
    /// </summary>
    /// <remarks>
    /// 与 <c>AISystem</c> 同构，作为 <c>GameWorld</c> 的一等公民参与逻辑帧；
    /// 按实例的 LOD 档位决定更新策略（EveryFrame / Throttled(2) / EventDriven / Paused）。
    /// </remarks>
    public sealed class AnimationLogicSystem : ITickable, IAnimationSyncPhaseSource
    {
        private readonly List<AnimationLogicInstance> _instances = new List<AnimationLogicInstance>();
        private int _nextId;
        private long _frame;

        /// <summary>已注册实例（只读）。</summary>
        public IReadOnlyList<AnimationLogicInstance> Instances
        {
            get { return _instances; }
        }

        /// <summary>实例数量。</summary>
        public int Count
        {
            get { return _instances.Count; }
        }

        /// <summary>
        /// 创建并注册一个动画实例。
        /// </summary>
        /// <param name="definition">状态机定义。</param>
        public AnimationLogicInstance Create(AnimationStateMachineDef definition)
        {
            var instance = new AnimationLogicInstance(_nextId++);
            instance.SetDefinition(definition);
            Register(instance);
            return instance;
        }

        /// <summary>
        /// 注册已有实例。
        /// </summary>
        /// <param name="instance">实例。</param>
        public void Register(AnimationLogicInstance instance)
        {
            if (instance == null || _instances.Contains(instance))
            {
                return;
            }

            instance.SyncPhaseSource = this;
            _instances.Add(instance);
        }

        /// <summary>
        /// 注销实例。
        /// </summary>
        /// <param name="instance">实例。</param>
        public bool Unregister(AnimationLogicInstance instance)
        {
            if (instance == null)
            {
                return false;
            }

            if (!_instances.Remove(instance))
            {
                return false;
            }

            instance.SyncPhaseSource = null;
            return true;
        }

        /// <inheritdoc />
        public void Tick()
        {
            _frame++;
            double baseDelta = HNLogicTime.DeltaTime;

            for (int i = 0; i < _instances.Count; i++)
            {
                AnimationLogicInstance instance = _instances[i];
                switch (AnimationLodCalculator.GetUpdatePolicy(instance.LodLevel))
                {
                    case AnimationUpdatePolicy.EveryFrame:
                        instance.Tick(baseDelta);
                        break;

                    case AnimationUpdatePolicy.Throttled:
                        if ((_frame & 1) == 0)
                        {
                            instance.Tick(baseDelta * 2d);
                        }

                        break;

                    case AnimationUpdatePolicy.EventDriven:
                        if (NeedsEventTick(instance))
                        {
                            instance.Tick(baseDelta);
                        }

                        break;

                    default:
                        // Paused：不推进时间，但保持快照可读
                        break;
                }
            }
        }

        /// <inheritdoc />
        public void LateTick()
        {
        }

        /// <summary>
        /// 清空所有实例。
        /// </summary>
        public void Clear()
        {
            _instances.Clear();
            _nextId = 0;
            _frame = 0;
        }

        /// <inheritdoc />
        public bool TryGetPhase(int stateHash, out double phase)
        {
            for (int i = 0; i < _instances.Count; i++)
            {
                AnimationLogicInstance instance = _instances[i];
                if (instance.CurrentStateHash == stateHash)
                {
                    phase = instance.NormalizedTime;
                    return true;
                }
            }

            phase = 0d;
            return false;
        }

        private static bool NeedsEventTick(AnimationLogicInstance instance)
        {
            if (instance.Requests.PendingCount > 0)
            {
                return true;
            }

            IReadOnlyList<Montage.AnimationMontagePlayer> montages = instance.Montages;
            for (int i = 0; i < montages.Count; i++)
            {
                if (montages[i].IsPlaying)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
