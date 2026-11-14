using System;
using System.Collections.Generic;
using HN.Framework.Core.Driver.Common;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.Montage;
using HN.Framework.Core.Level.Logic.Animation.Sync;
using HN.Framework.Core.Level.Logic.Animation.Transition;
using HN.Framework.Core.Level.Logic.Animation.Warping;

namespace HN.Framework.Core.Level.Logic.Animation
{
    /// <summary>
    /// 动画逻辑实例：单角色动画逻辑层（Layer1~Layer5）的运行时。
    /// </summary>
    /// <remarks>
    /// 每帧顺序：注入世界快照（外部写入）→ 请求仲裁 → 转换求值 → 时间推进/事件触发 →
    /// 运动意图生成（含可选扭曲）→ Montage 推进 → 写回 <see cref="AnimationStateSnapshot"/>。
    /// 所有时间推进使用 <see cref="HNLogicTime.DeltaTime"/>，由 <see cref="AnimationLogicSystem"/> 调度。
    /// </remarks>
    public sealed class AnimationLogicInstance : ITickable
    {
        private const int MaxActiveMontages = 2;

        private readonly AnimationStateSnapshot _snapshot = new AnimationStateSnapshot();
        private readonly AnimationRequestBuffer _requests = new AnimationRequestBuffer();
        private readonly AnimationTransitionState _transition = new AnimationTransitionState();
        private readonly AnimationMotionWarping _warping = new AnimationMotionWarping();
        private readonly Rig.InteractionIKDirector _interactionIK = new Rig.InteractionIKDirector();
        private readonly List<AnimationMontagePlayer> _montages = new List<AnimationMontagePlayer>(MaxActiveMontages);
        private readonly List<AnimationMontageDef> _montageQueue = new List<AnimationMontageDef>(4);
        private readonly HashSet<int> _firedOnceEvents = new HashSet<int>();
        private readonly AnimationAdditiveLayers _additiveLayers = new AnimationAdditiveLayers();
        private readonly Dictionary<int, AnimationSyncClipEntry> _clipEntries = new Dictionary<int, AnimationSyncClipEntry>();

        private AnimationStateMachineDef _definition;
        private AnimationStateDef _currentState;
        private MotionIntent _motionIntent;
        private bool _stateFinished;

        /// <summary>实例 Id（调试用）。</summary>
        public int Id { get; }

        /// <summary>当前状态机定义。</summary>
        public AnimationStateMachineDef Definition
        {
            get { return _definition; }
        }

        /// <summary>世界快照（Layer1 输入）。每帧由移动/战斗等模块写入。</summary>
        public AnimationWorldSnapshot World;

        /// <summary>逻辑层输出快照。</summary>
        public AnimationStateSnapshot Snapshot
        {
            get { return _snapshot; }
        }

        /// <summary>请求双缓冲。</summary>
        public AnimationRequestBuffer Requests
        {
            get { return _requests; }
        }

        /// <summary>过渡运行时状态。</summary>
        public AnimationTransitionState Transition
        {
            get { return _transition; }
        }

        /// <summary>运动扭曲运行时。</summary>
        public AnimationMotionWarping Warping
        {
            get { return _warping; }
        }

        /// <summary>交互 IK 导演（Montage 通知负载 <c>ik:</c> 自动驱动）。</summary>
        public Rig.InteractionIKDirector InteractionIK
        {
            get { return _interactionIK; }
        }

        /// <summary>当前状态哈希。</summary>
        public int CurrentStateHash { get; private set; }

        /// <summary>当前状态归一化时间 [0,1]。</summary>
        public double NormalizedTime { get; private set; }

        /// <summary>播放速度倍率（实例级，与状态级 Speed 相乘）。</summary>
        public double Speed { get; set; } = 1d;

        /// <summary>当前状态是否已播放到末尾（非循环状态）。</summary>
        public bool IsStateFinished
        {
            get { return _stateFinished; }
        }

        /// <summary>当前 LOD 档位。</summary>
        public AnimationLodLevel LodLevel { get; private set; } = AnimationLodLevel.Full;

        /// <summary>同步组定义（可空）。</summary>
        public AnimationSyncGroupDef SyncGroup { get; set; }

        /// <summary>同组相位来源（由 <see cref="AnimationLogicSystem"/> 注入）。</summary>
        public IAnimationSyncPhaseSource SyncPhaseSource { get; set; }

        /// <summary>本帧运动意图（每帧覆盖写入，由移动系统消费）。</summary>
        public MotionIntent MotionIntent
        {
            get { return _motionIntent; }
        }

        /// <summary>当前活跃的 Montage 播放器（只读）。</summary>
        public IReadOnlyList<AnimationMontagePlayer> Montages
        {
            get { return _montages; }
        }

        /// <summary>Additive 层运行时集合（上限 4 层）。</summary>
        public AnimationAdditiveLayers AdditiveLayers
        {
            get { return _additiveLayers; }
        }

        /// <summary>
        /// 添加或更新 Additive 层（等价于 <see cref="AnimationAdditiveLayers.Set"/>，并在下帧快照中生效）。
        /// </summary>
        /// <param name="additiveClipHash">Additive 片段哈希。</param>
        /// <param name="weight">权重 [0,1]。</param>
        /// <param name="maskId">骨骼遮罩 Id，0 表示全身。</param>
        /// <returns>是否成功；层数已满且为新层时返回 <c>false</c>。</returns>
        public bool SetAdditiveLayer(int additiveClipHash, double weight, int maskId = 0)
        {
            bool applied = _additiveLayers.Set(additiveClipHash, weight, maskId);
            if (applied)
            {
                _snapshot.MarkStructureChanged();
            }

            return applied;
        }

        /// <summary>
        /// 移除 Additive 层。
        /// </summary>
        /// <param name="additiveClipHash">Additive 片段哈希。</param>
        /// <returns>是否移除成功。</returns>
        public bool RemoveAdditiveLayer(int additiveClipHash)
        {
            bool removed = _additiveLayers.Remove(additiveClipHash);
            if (removed)
            {
                _snapshot.MarkStructureChanged();
            }

            return removed;
        }

        /// <summary>
        /// 清空所有 Additive 层。
        /// </summary>
        public void ClearAdditiveLayers()
        {
            if (_additiveLayers.Count == 0)
            {
                return;
            }

            _additiveLayers.Clear();
            _snapshot.MarkStructureChanged();
        }

        /// <summary>
        /// 构造实例。
        /// </summary>
        /// <param name="id">实例 Id。</param>
        public AnimationLogicInstance(int id)
        {
            Id = id;
            for (int i = 0; i < MaxActiveMontages; i++)
            {
                _montages.Add(new AnimationMontagePlayer());
            }
        }

        /// <summary>
        /// 设置状态机定义并立即进入默认状态。
        /// </summary>
        /// <param name="definition">状态机定义。</param>
        public void SetDefinition(AnimationStateMachineDef definition)
        {
            _definition = definition;
            _requests.Clear();
            _montageQueue.Clear();
            for (int i = 0; i < _montages.Count; i++)
            {
                _montages[i].Reset();
            }

            _transition.Reset();
            _warping.Reset();
            _clipEntries.Clear();
            _stateFinished = false;
            CurrentStateHash = AnimationHash.Empty;
            _currentState = null;
            NormalizedTime = 0d;

            if (definition == null)
            {
                Snapshot.ClearLayers();
                Snapshot.MarkStructureChanged();
                return;
            }

            if (definition.ContainsState(definition.DefaultStateHash))
            {
                SwitchState(definition.DefaultStateHash, AnimationTransitionPolicy.None, 0d, false);
            }

            Snapshot.MarkStructureChanged();
            PublishSnapshot();
        }

        /// <summary>
        /// 设置 LOD 档位。被剔除（Culled）时停止推进。
        /// </summary>
        /// <param name="level">档位。</param>
        public void SetLodLevel(AnimationLodLevel level)
        {
            if (LodLevel == level)
            {
                return;
            }

            LodLevel = level;
            _snapshot.LodLevel = level;
            _snapshot.MarkStructureChanged();
        }

        /// <summary>
        /// 提交一个动画请求。
        /// </summary>
        /// <param name="request">请求。</param>
        public void Submit(in AnimationRequest request)
        {
            _requests.Submit(in request);
        }

        /// <summary>
        /// 请求切换到指定状态（便捷方法）。
        /// </summary>
        /// <param name="stateHash">目标状态哈希。</param>
        /// <param name="priority">优先级。</param>
        /// <param name="duration">过渡时长（0 表示使用状态默认值）。</param>
        /// <param name="policy">过渡策略。</param>
        /// <param name="restart">目标状态与当前相同时是否重播。</param>
        public bool RequestState(int stateHash, byte priority = 0, double duration = 0d, AnimationTransitionPolicy policy = AnimationTransitionPolicy.None, bool restart = false)
        {
            var request = AnimationRequest.Create(stateHash, priority, AnimationRequestSource.Gameplay);
            request.TransitionDuration = duration;
            request.Policy = policy;
            request.Restart = restart;
            return SwitchState(stateHash, policy, duration, restart, priority);
        }

        /// <summary>
        /// 直接把相位定位到指定归一化时间（远端重建/回滚用）。
        /// </summary>
        /// <param name="normalizedTime">归一化时间，自动夹到 [0,1]。</param>
        public void SeekNormalizedTime(double normalizedTime)
        {
            NormalizedTime = normalizedTime < 0d ? 0d : (normalizedTime > 1d ? 1d : normalizedTime);
            Snapshot.NormalizedTime = NormalizedTime;
            Snapshot.MarkStructureChanged();
        }

        /// <summary>
        /// 开始一次运动扭曲。
        /// </summary>
        /// <param name="def">扭曲定义（可空，null 表示命中目标但不扭曲）。</param>
        /// <param name="target">目标位置/朝向。</param>
        /// <param name="startFacing">起始朝向（弧度）。</param>
        public void BeginMotionWarp(MotionWarpingDef def, AnimationWarpTarget target, double startFacing)
        {
            if (_currentState == null)
            {
                return;
            }

            var start = AnimationWarpTarget.Create(AnimationVector.Zero, startFacing);
            _warping.Begin(def, start, target, _currentState.RootMotionDelta, _currentState.RootMotionFacingDelta);
        }

        /// <summary>
        /// 结束运动扭曲。
        /// </summary>
        public void EndMotionWarp()
        {
            _warping.End();
        }

        /// <summary>
        /// 消费并清空本帧运动意图。
        /// </summary>
        public MotionIntent ConsumeMotionIntent()
        {
            MotionIntent intent = _motionIntent;
            _motionIntent = MotionIntent.Empty;
            return intent;
        }

        /// <summary>
        /// 播放 Montage。高优先级打断当前同槽位 Montage，低优先级排队。
        /// </summary>
        /// <param name="def">Montage 定义。</param>
        /// <param name="section">起始段落名。</param>
        /// <returns>立即开始播放返回 <c>true</c>；排队返回 <c>false</c>。</returns>
        public bool PlayMontage(AnimationMontageDef def, string section = null)
        {
            if (def == null)
            {
                return false;
            }

            AnimationMontagePlayer current = FindMontageInSlot(def.Slot);
            if (current != null && current.IsPlaying && current.Def != null)
            {
                bool canInterrupt = current.CanBeInterrupted(def.Priority, false)
                                    && def.Priority >= current.Def.Priority;

                if (!canInterrupt)
                {
                    _montageQueue.Add(def);
                    return false;
                }

                current.Reset();
                _snapshot.MarkStructureChanged();
            }

            AnimationMontagePlayer free = FindFreeMontagePlayer();
            free.Play(def, section);
            _snapshot.MarkStructureChanged();
            return true;
        }

        /// <summary>
        /// 停止指定哈希的 Montage；hash 为 0 时停止全部。
        /// </summary>
        /// <param name="montageHash">Montage 哈希。</param>
        public void StopMontage(int montageHash = AnimationHash.Empty)
        {
            for (int i = 0; i < _montages.Count; i++)
            {
                AnimationMontagePlayer player = _montages[i];
                if (player.Def == null)
                {
                    continue;
                }

                if (montageHash == AnimationHash.Empty || player.Def.Hash == montageHash)
                {
                    player.Reset();
                }
            }

            if (montageHash == AnimationHash.Empty)
            {
                _montageQueue.Clear();
            }

            _snapshot.MarkStructureChanged();
        }

        /// <inheritdoc />
        public void Tick()
        {
            Tick(HNLogicTime.DeltaTime);
        }

        /// <summary>
        /// 以指定时间增量推进（供 LOD 降采样时使用 2×dt）。
        /// </summary>
        /// <param name="deltaTime">时间增量（秒）。</param>
        public void Tick(double deltaTime)
        {
            if (deltaTime < 0d)
            {
                deltaTime = 0d;
            }

            _snapshot.ClearEvents();
            _snapshot.LodLevel = LodLevel;

            if (_definition == null)
            {
                return;
            }

            if (LodLevel == AnimationLodLevel.Culled)
            {
                PublishSnapshot();
                return;
            }

            DrainRequests();
            EvaluateTransitions();
            Advance(deltaTime);
            int eventStart = _snapshot.Events.Count;
            TickMontages(deltaTime);
            ApplyInteractionEvents(eventStart);
            _interactionIK.Tick(deltaTime);
            _transition.Tick(deltaTime);
            PublishSnapshot();
        }

        /// <inheritdoc />
        public void LateTick()
        {
        }

        /// <summary>
        /// 清空运行时状态（保留定义）。
        /// </summary>
        public void Reset()
        {
            _requests.Clear();
            _transition.Reset();
            _warping.Reset();
            _interactionIK.Reset();
            _montageQueue.Clear();
            _firedOnceEvents.Clear();
            _additiveLayers.Clear();
            _stateFinished = false;
            _motionIntent = MotionIntent.Empty;

            for (int i = 0; i < _montages.Count; i++)
            {
                _montages[i].Reset();
            }

            if (_definition != null && _definition.ContainsState(_definition.DefaultStateHash))
            {
                CurrentStateHash = AnimationHash.Empty;
                NormalizedTime = 0d;
                SwitchState(_definition.DefaultStateHash, AnimationTransitionPolicy.None, 0d, true);
            }

            _snapshot.MarkStructureChanged();
        }

        private void DrainRequests()
        {
            _requests.Swap();
            if (_requests.TryDequeueHighest(out AnimationRequest request))
            {
                ApplyRequest(in request);
                while (_requests.TryDequeueHighest(out _))
                {
                }
            }
        }

        private void ApplyRequest(in AnimationRequest request)
        {
            // 低优先级请求不得打断高优先级状态（文档 15 的仲裁规则；状态机内部转换不受此限）
            if (_currentState != null && request.Priority < _currentState.Priority && !request.Restart)
            {
                return;
            }

            SwitchState(request.StateHash, request.Policy, request.TransitionDuration, request.Restart, request.Priority);
        }

        private bool SwitchState(int stateHash, AnimationTransitionPolicy policy, double duration, bool restart, byte priority = 0)
        {
            if (_definition == null || !_definition.ContainsState(stateHash))
            {
                return false;
            }

            if (stateHash == CurrentStateHash && !restart)
            {
                return false;
            }

            AnimationStateDef target = _definition.GetState(stateHash);
            if (target == null)
            {
                return false;
            }

            int from = CurrentStateHash;
            AnimationTransitionPolicy effectivePolicy = policy != AnimationTransitionPolicy.None ? policy : target.TransitionPolicy;
            double effectiveDuration = duration > 0d ? duration : target.TransitionDuration;

            _transition.Begin(effectivePolicy, effectiveDuration, from, stateHash);

            CurrentStateHash = stateHash;
            _currentState = target;
            _stateFinished = false;
            NormalizedTime = ResolveStartPhase(target);
            _firedOnceEvents.Clear();

            if (from != AnimationHash.Empty)
            {
                _snapshot.MarkStructureChanged();
            }

            return true;
        }

        private double ResolveStartPhase(AnimationStateDef target)
        {
            if (!target.UseSyncMatch || SyncGroup == null || SyncPhaseSource == null)
            {
                return 0d;
            }

            int leaderHash = SyncGroup.ResolveLeader();
            if (leaderHash == AnimationHash.Empty || leaderHash == target.Hash)
            {
                return 0d;
            }

            AnimationStateDef leader = _definition.GetState(leaderHash);
            if (leader == null || !SyncPhaseSource.TryGetPhase(leaderHash, out double leaderPhase))
            {
                return 0d;
            }

            AnimationSyncClipEntry source = GetClipEntry(leader);
            AnimationSyncClipEntry dest = GetClipEntry(target);
            return AnimationSyncMatcher.MatchPhase(leaderPhase, source, dest, SyncGroup.Semantic, SyncGroup.Mode, 0d);
        }

        private void EvaluateTransitions()
        {
            if (_currentState == null || _currentState.Transitions.Count == 0)
            {
                return;
            }

            AnimationTransitionDef best = null;
            int bestPriority = int.MinValue;

            for (int i = 0; i < _currentState.Transitions.Count; i++)
            {
                AnimationTransitionDef transition = _currentState.Transitions[i];
                if (transition == null)
                {
                    continue;
                }

                if (NormalizedTime < transition.MinNormalizedTime || NormalizedTime > transition.MaxNormalizedTime)
                {
                    continue;
                }

                if (!AnimationConditionEvaluator.Evaluate(transition.Condition, World, NormalizedTime, _stateFinished))
                {
                    continue;
                }

                if (transition.Priority > bestPriority)
                {
                    bestPriority = transition.Priority;
                    best = transition;
                }
            }

            if (best != null)
            {
                SwitchState(best.TargetStateHash, best.Policy, best.Duration, false);
            }
        }

        private void Advance(double deltaTime)
        {
            if (_currentState == null)
            {
                return;
            }

            double duration = _currentState.Duration;
            double effectiveSpeed = Speed * _currentState.Speed;
            double previous = NormalizedTime;
            double deltaNormalized = 0d;

            if (duration > 0d && deltaTime > 0d)
            {
                deltaNormalized = (deltaTime * effectiveSpeed) / duration;

                if (_currentState.Loop)
                {
                    NormalizedTime = Wrap01(NormalizedTime + deltaNormalized);
                }
                else
                {
                    NormalizedTime += deltaNormalized;
                    if (NormalizedTime >= 1d)
                    {
                        NormalizedTime = 1d;
                        _stateFinished = true;
                    }
                }
            }

            FireStateEvents(previous, deltaNormalized);
            BuildMotionIntent(deltaNormalized);
        }

        private void FireStateEvents(double previous, double deltaNormalized)
        {
            if (_currentState == null || _currentState.Events.Count == 0 || deltaNormalized <= 0d)
            {
                return;
            }

            bool wrapped = NormalizedTime < previous;
            for (int i = 0; i < _currentState.Events.Count; i++)
            {
                AnimationStateEventDef evt = _currentState.Events[i];
                if (evt == null)
                {
                    continue;
                }

                bool crossed = wrapped
                    ? evt.NormalizedTime > previous || evt.NormalizedTime <= NormalizedTime
                    : evt.NormalizedTime > previous && evt.NormalizedTime <= NormalizedTime;

                if (!crossed)
                {
                    continue;
                }

                if (evt.OncePerPlay && _firedOnceEvents.Contains(i))
                {
                    continue;
                }

                _firedOnceEvents.Add(i);
                _snapshot.Events.Add(new AnimationFrameEvent
                {
                    EventHash = evt.EventHash,
                    Payload = evt.Payload,
                    NormalizedTime = evt.NormalizedTime,
                    StateHash = CurrentStateHash,
                });
            }
        }

        private void BuildMotionIntent(double deltaNormalized)
        {
            if (_currentState == null || deltaNormalized <= 0d)
            {
                _motionIntent = MotionIntent.Empty;
                return;
            }

            AnimationVector delta = _currentState.RootMotionDelta * deltaNormalized;
            double facing = _currentState.RootMotionFacingDelta * deltaNormalized;

            if (_warping.IsActive)
            {
                AnimationWarpResult result = _warping.Evaluate(NormalizedTime, delta, facing);
                delta = result.Delta;
                facing = result.FacingDelta;
            }

            _motionIntent = MotionIntent.Create(delta, facing);
        }

        private void ApplyInteractionEvents(int startIndex)
        {
            for (int i = startIndex; i < _snapshot.Events.Count; i++)
            {
                AnimationFrameEvent frameEvent = _snapshot.Events[i];
                if (Rig.InteractionIKRequest.TryParse(frameEvent.Payload, out Rig.InteractionIKRequest request))
                {
                    _interactionIK.Play(request);
                }
            }
        }

        private void TickMontages(double deltaTime)
        {
            for (int i = 0; i < _montages.Count; i++)
            {
                AnimationMontagePlayer player = _montages[i];
                if (player.Def == null || !player.IsPlaying)
                {
                    continue;
                }

                if (player.Tick(deltaTime, _snapshot.Events))
                {
                    player.Reset();
                    _snapshot.MarkStructureChanged();
                }
            }

            if (_montageQueue.Count == 0)
            {
                return;
            }

            AnimationMontageDef next = _montageQueue[0];
            _montageQueue.RemoveAt(0);
            PlayMontage(next);
        }

        private void PublishSnapshot()
        {
            _snapshot.DominantStateHash = CurrentStateHash;
            _snapshot.NormalizedTime = NormalizedTime;
            _snapshot.Speed = Speed * (_currentState?.Speed ?? 1d);
            _snapshot.TransitionPolicy = _transition.Policy;
            _snapshot.TransitionDuration = _transition.Duration;
            _snapshot.IsTransitioning = _transition.IsActive;
            _snapshot.TransitionProgress = _transition.Progress;
            _snapshot.PreviousStateHash = _transition.IsActive ? _transition.FromStateHash : AnimationHash.Empty;
            _snapshot.LodLevel = LodLevel;
            _additiveLayers.CopyTo(_snapshot.Additives);

            if (_currentState == null)
            {
                _snapshot.Layers.Clear();
                _snapshot.Montages.Clear();
                return;
            }

            bool crossFade = _transition.IsActive && _transition.Policy == AnimationTransitionPolicy.CrossFade;

            if (crossFade && _definition != null && _definition.ContainsState(_transition.FromStateHash))
            {
                AnimationStateDef fromState = _definition.GetState(_transition.FromStateHash);
                _snapshot.SetLayer(0, new AnimationLayerSnapshot
                {
                    LayerIndex = 0,
                    StateHash = fromState.Hash,
                    NormalizedTime = NormalizedTime,
                    Weight = _transition.SourceWeight,
                    Loop = fromState.Loop,
                    BlendMode = AnimationLayerBlendMode.Override,
                });

                _snapshot.SetLayer(1, new AnimationLayerSnapshot
                {
                    LayerIndex = 1,
                    StateHash = CurrentStateHash,
                    NormalizedTime = NormalizedTime,
                    Weight = _transition.TargetWeight,
                    Loop = _currentState.Loop,
                    BlendMode = AnimationLayerBlendMode.Override,
                });
            }
            else
            {
                int count = _snapshot.Layers.Count;
                _snapshot.SetLayer(0, new AnimationLayerSnapshot
                {
                    LayerIndex = 0,
                    StateHash = CurrentStateHash,
                    NormalizedTime = NormalizedTime,
                    Weight = 1d,
                    Loop = _currentState.Loop,
                    BlendMode = AnimationLayerBlendMode.Override,
                });

                if (count > 1)
                {
                    _snapshot.Layers.RemoveRange(1, count - 1);
                }
            }

            _snapshot.Montages.Clear();
            for (int i = 0; i < _montages.Count; i++)
            {
                AnimationMontagePlayer player = _montages[i];
                if (player.Def == null || (!player.IsPlaying && player.IsFinished))
                {
                    continue;
                }

                _snapshot.Montages.Add(new AnimationMontageLayerSnapshot
                {
                    MontageHash = player.Def.Hash,
                    NormalizedTime = player.NormalizedTime,
                    Weight = player.Weight,
                    Slot = player.Def.Slot,
                    MaskId = player.Def.MaskId,
                });
            }
        }

        private AnimationMontagePlayer FindMontageInSlot(AnimationMontageSlot slot)
        {
            for (int i = 0; i < _montages.Count; i++)
            {
                AnimationMontagePlayer player = _montages[i];
                if (player.Def != null && player.Def.Slot == slot && (player.IsPlaying || player.Weight > 0d))
                {
                    return player;
                }
            }

            return null;
        }

        private AnimationMontagePlayer FindFreeMontagePlayer()
        {
            for (int i = 0; i < _montages.Count; i++)
            {
                if (_montages[i].Def == null)
                {
                    return _montages[i];
                }
            }

            return _montages[_montages.Count - 1];
        }

        private AnimationSyncClipEntry GetClipEntry(AnimationStateDef state)
        {
            AnimationSyncClipEntry entry;
            if (_clipEntries.TryGetValue(state.Hash, out entry))
            {
                return entry;
            }

            entry = new AnimationSyncClipEntry
            {
                StateHash = state.Hash,
                Duration = state.Duration,
                Loop = state.Loop,
            };

            for (int i = 0; i < state.SyncMarkers.Count; i++)
            {
                entry.AddMarker(state.SyncMarkers[i].NormalizedTime, state.SyncMarkers[i].Semantic);
            }

            _clipEntries.Add(state.Hash, entry);
            return entry;
        }

        private static double Wrap01(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return 0d;
            }

            double wrapped = value % 1d;
            return wrapped < 0d ? wrapped + 1d : wrapped;
        }
    }
}
