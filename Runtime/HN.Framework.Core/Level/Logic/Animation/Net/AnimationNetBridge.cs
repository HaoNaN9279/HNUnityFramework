using System;

namespace HN.Framework.Core.Level.Logic.Animation.Net
{
    /// <summary>
    /// 逻辑层与网络之间的动画状态桥（文档 19）：本端按 15Hz 采样发送，远端按相位外推重建。
    /// </summary>
    /// <remarks>
    /// 桥本身不依赖任何网络库，只做「快照 ↔ 量化包」的转换与远端重建策略，
    /// 传输层（FishNet/自研）只需在收到包时调用 <see cref="ApplyRemote"/>。
    /// 状态哈希在包内为 16bit 量化值，因此远端重建通过状态机的量化哈希反查完整哈希。
    /// </remarks>
    public sealed class AnimationNetBridge
    {
        /// <summary>网络驱动状态切换时使用的请求优先级（抢占本地请求）。</summary>
        public byte RemotePriority { get; set; } = 255;

        /// <summary>单次外推允许的最大时间步长（秒），防止长间隔跳变。</summary>
        public double MaxExtrapolationStep { get; set; } = 0.1d;

        /// <summary>绑定的逻辑实例。</summary>
        public AnimationLogicInstance Instance { get; }

        /// <summary>发送节流器。</summary>
        public AnimationStateSender Sender { get; }

        /// <summary>
        /// 创建桥。
        /// </summary>
        /// <param name="instance">被同步的逻辑实例。</param>
        /// <param name="sender">发送节流器（可空）。</param>
        public AnimationNetBridge(AnimationLogicInstance instance, AnimationStateSender sender = null)
        {
            Instance = instance ?? throw new ArgumentNullException(nameof(instance));
            Sender = sender ?? new AnimationStateSender();
        }

        /// <summary>
        /// 采样本帧是否需要发送状态包。
        /// </summary>
        /// <param name="deltaTime">帧间隔。</param>
        /// <param name="state">量化后的状态包。</param>
        public bool TrySend(double deltaTime, out AnimationNetState state)
        {
            return Sender.ShouldSend(Instance.Snapshot, deltaTime, out state);
        }

        /// <summary>
        /// 应用远端状态包：必要时切换状态，并按包内速度外推相位。
        /// </summary>
        /// <param name="state">远端状态包。</param>
        /// <param name="deltaTime">距离上一包的间隔。</param>
        /// <returns>是否发生了状态切换。</returns>
        public bool ApplyRemote(in AnimationNetState state, double deltaTime)
        {
            if (Instance.Definition == null)
            {
                return false;
            }

            bool switched = false;
            if (TryResolveState(state.StateHash, out int stateHash) && stateHash != Instance.CurrentStateHash)
            {
                switched = Instance.RequestState(stateHash, RemotePriority);
            }

            double speed = state.Speed / AnimationNetCodec.SpeedScale;
            if (speed <= 0d)
            {
                speed = 1d;
            }

            Instance.Speed = speed;

            double step = deltaTime < 0d ? 0d : (deltaTime > MaxExtrapolationStep ? MaxExtrapolationStep : deltaTime);
            double extrapolated = AnimationNetCodec.Extrapolate(
                state.NormalizedTime / 65535d, speed, step, state.Loop);
            Instance.SeekNormalizedTime(extrapolated);
            return switched;
        }

        /// <summary>
        /// 用 16bit 量化哈希在状态机中反查完整哈希。
        /// </summary>
        /// <param name="quantizedHash">包内哈希。</param>
        /// <param name="stateHash">状态机中的完整哈希。</param>
        public bool TryResolveState(ushort quantizedHash, out int stateHash)
        {
            stateHash = AnimationHash.Empty;
            if (Instance.Definition == null)
            {
                return false;
            }

            var states = Instance.Definition.States;
            for (int i = 0; i < states.Count; i++)
            {
                int hash = states[i].Hash;
                if ((ushort)(hash & 0xFFFF) == quantizedHash)
                {
                    stateHash = hash;
                    return true;
                }
            }

            return false;
        }
    }
}
