using System;

namespace HN.Framework.Core.Level.Logic.Animation.Net
{
    /// <summary>
    /// 网络同步的动画状态包（量化后）。默认 15Hz 发送，变化驱动立即发送。
    /// </summary>
    public struct AnimationNetState
    {
        /// <summary>主导状态哈希（16bit 量化）。</summary>
        public ushort StateHash;

        /// <summary>归一化时间（16bit）。</summary>
        public ushort NormalizedTime;

        /// <summary>播放速度（8bit，1/64 精度）。</summary>
        public byte Speed;

        /// <summary>标志位：bit0 过渡中，bit1 循环，bit2 播完。</summary>
        public byte Flags;

        /// <summary>是否处于过渡。</summary>
        public bool IsTransitioning => (Flags & 1) != 0;

        /// <summary>是否循环。</summary>
        public bool Loop => (Flags & 2) != 0;

        /// <summary>是否播放结束。</summary>
        public bool IsFinished => (Flags & 4) != 0;

        /// <summary>包大小（字节）。</summary>
        public const int SizeInBytes = 6;
    }

    /// <summary>
    /// 动画状态量化/反量化与打包工具。
    /// </summary>
    public static class AnimationNetCodec
    {
        /// <summary>量化速度精度。</summary>
        public const double SpeedScale = 64d;

        /// <summary>
        /// 从快照量化出网络状态。
        /// </summary>
        public static AnimationNetState Quantize(AnimationStateSnapshot snapshot)
        {
            var net = new AnimationNetState
            {
                StateHash = (ushort)(snapshot.DominantStateHash & 0xFFFF),
                NormalizedTime = (ushort)Math.Round(Math.Max(0d, Math.Min(1d, snapshot.NormalizedTime)) * 65535d),
                Speed = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(snapshot.Speed * SpeedScale))),
            };

            byte flags = 0;
            if (snapshot.IsTransitioning)
            {
                flags |= 1;
            }

            if (snapshot.TryGetLayer(0, out AnimationLayerSnapshot layer) && layer.Loop)
            {
                flags |= 2;
            }

            if (snapshot.NormalizedTime >= 1d && (flags & 2) == 0)
            {
                flags |= 4;
            }

            net.Flags = flags;
            return net;
        }

        /// <summary>
        /// 把网络状态写回快照（远端重建）。
        /// </summary>
        public static void Apply(in AnimationNetState net, AnimationStateSnapshot snapshot)
        {
            snapshot.DominantStateHash = net.StateHash;
            snapshot.NormalizedTime = net.NormalizedTime / 65535d;
            snapshot.Speed = net.Speed / SpeedScale;
            snapshot.IsTransitioning = net.IsTransitioning;
            snapshot.MarkStructureChanged();
        }

        /// <summary>写入字节缓冲。</summary>
        public static int Write(in AnimationNetState state, byte[] buffer, int offset)
        {
            buffer[offset] = (byte)(state.StateHash & 0xFF);
            buffer[offset + 1] = (byte)(state.StateHash >> 8);
            buffer[offset + 2] = (byte)(state.NormalizedTime & 0xFF);
            buffer[offset + 3] = (byte)(state.NormalizedTime >> 8);
            buffer[offset + 4] = state.Speed;
            buffer[offset + 5] = state.Flags;
            return AnimationNetState.SizeInBytes;
        }

        /// <summary>从字节缓冲读取。</summary>
        public static AnimationNetState Read(byte[] buffer, int offset)
        {
            return new AnimationNetState
            {
                StateHash = (ushort)(buffer[offset] | (buffer[offset + 1] << 8)),
                NormalizedTime = (ushort)(buffer[offset + 2] | (buffer[offset + 3] << 8)),
                Speed = buffer[offset + 4],
                Flags = buffer[offset + 5],
            };
        }

        /// <summary>
        /// 远端相位外推：按播放速度推进归一化时间。
        /// </summary>
        public static double Extrapolate(double normalizedTime, double speed, double deltaTime, bool loop)
        {
            double next = normalizedTime + speed * deltaTime;
            if (loop)
            {
                return next - Math.Floor(next);
            }

            return Math.Max(0d, Math.Min(1d, next));
        }
    }

    /// <summary>
    /// 状态发送节流器：默认 15Hz，状态变化立即发送。
    /// </summary>
    public sealed class AnimationStateSender
    {
        private double _accumulated;
        private AnimationNetState _last;
        private bool _hasLast;

        /// <summary>发送间隔（秒），默认 1/15。</summary>
        public double Interval { get; set; } = 1d / 15d;

        /// <summary>
        /// 相关性过滤（文档 19 复用 LOD）：LOD 高于该档位的实例不参与同步。
        /// 默认 <see cref="AnimationLodLevel.Simplified"/>，即仅剔除 Culled。
        /// </summary>
        public AnimationLodLevel MaxLodLevel { get; set; } = AnimationLodLevel.Simplified;

        /// <summary>
        /// 采样一帧，返回是否需要发送。
        /// </summary>
        public bool ShouldSend(AnimationStateSnapshot snapshot, double deltaTime, out AnimationNetState state)
        {
            state = AnimationNetCodec.Quantize(snapshot);
            _accumulated += deltaTime;

            if (snapshot.LodLevel > MaxLodLevel)
            {
                _hasLast = false;
                return false;
            }

            bool changed = !_hasLast || state.StateHash != _last.StateHash || state.Flags != _last.Flags;
            if (changed || _accumulated >= Interval)
            {
                _accumulated = 0d;
                _last = state;
                _hasLast = true;
                return true;
            }

            return false;
        }

        /// <summary>重置。</summary>
        public void Reset()
        {
            _accumulated = 0d;
            _hasLast = false;
        }
    }
}
