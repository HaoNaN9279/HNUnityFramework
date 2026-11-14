using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;

namespace HN.Framework.Core.Level.Logic.Animation.Net
{
    /// <summary>
    /// 回滚帧：逻辑实例在某一逻辑帧的确定性快照。
    /// </summary>
    public struct AnimationRollbackFrame
    {
        /// <summary>逻辑帧号。</summary>
        public ulong LogicFrame;

        /// <summary>状态哈希。</summary>
        public int StateHash;

        /// <summary>归一化时间。</summary>
        public double NormalizedTime;

        /// <summary>播放速度倍率。</summary>
        public double Speed;

        /// <summary>非循环状态是否已结束。</summary>
        public bool Finished;
    }

    /// <summary>
    /// 回滚缓冲：环形保存最近若干帧的动画状态，供确定性重放时恢复（文档 19）。
    /// </summary>
    public sealed class AnimationRollbackBuffer
    {
        private readonly List<AnimationRollbackFrame> _frames = new List<AnimationRollbackFrame>();
        private int _capacity;

        /// <summary>创建缓冲。</summary>
        public AnimationRollbackBuffer(int capacity = 120)
        {
            _capacity = capacity < 1 ? 1 : capacity;
        }

        /// <summary>容量（帧）。</summary>
        public int Capacity
        {
            get { return _capacity; }
            set
            {
                _capacity = value < 1 ? 1 : value;
                while (_frames.Count > _capacity)
                {
                    _frames.RemoveAt(0);
                }

            }
        }

        /// <summary>已存帧数。</summary>
        public int Count
        {
            get { return _frames.Count; }
        }

        /// <summary>最早帧号（空时为 0）。</summary>
        public ulong OldestFrame
        {
            get { return _frames.Count == 0 ? 0UL : _frames[0].LogicFrame; }
        }

        /// <summary>最新帧号（空时为 0）。</summary>
        public ulong NewestFrame
        {
            get { return _frames.Count == 0 ? 0UL : _frames[_frames.Count - 1].LogicFrame; }
        }

        /// <summary>记录当前实例状态。</summary>
        public void Capture(AnimationLogicInstance instance, ulong logicFrame)
        {
            if (instance == null)
            {
                return;
            }

            var frame = new AnimationRollbackFrame
            {
                LogicFrame = logicFrame,
                StateHash = instance.CurrentStateHash,
                NormalizedTime = instance.NormalizedTime,
                Speed = instance.Speed,
                Finished = instance.IsStateFinished,
            };

            // 同帧重复写入时覆盖末尾
            if (_frames.Count > 0 && _frames[_frames.Count - 1].LogicFrame == logicFrame)
            {
                _frames[_frames.Count - 1] = frame;
                return;
            }

            _frames.Add(frame);
            while (_frames.Count > _capacity)
            {
                _frames.RemoveAt(0);
            }

        }

        /// <summary>按帧号查找。</summary>
        public bool TryGet(ulong logicFrame, out AnimationRollbackFrame frame)
        {
            for (int i = _frames.Count - 1; i >= 0; i--)
            {
                if (_frames[i].LogicFrame == logicFrame)
                {
                    frame = _frames[i];
                    return true;
                }
            }

            frame = default;
            return false;
        }

        /// <summary>把实例恢复到指定帧；返回是否成功。</summary>
        public bool Restore(ulong logicFrame, AnimationLogicInstance instance)
        {
            if (instance == null || !TryGet(logicFrame, out AnimationRollbackFrame frame))
            {
                return false;
            }

            return Apply(in frame, instance);
        }

        /// <summary>应用一个帧快照到实例（不校验存在性）。</summary>
        public static bool Apply(in AnimationRollbackFrame frame, AnimationLogicInstance instance)
        {
            if (instance == null || instance.Definition == null || frame.StateHash == 0)
            {
                return false;
            }

            if (!instance.Definition.ContainsState(frame.StateHash))
            {
                return false;
            }

            if (instance.CurrentStateHash != frame.StateHash)
            {
                instance.RequestState(frame.StateHash, byte.MaxValue, 0d,
                    AnimationTransitionPolicy.None, true);
                instance.Tick(0d);
            }

            instance.SeekNormalizedTime(frame.NormalizedTime);
            instance.Speed = frame.Speed <= 0d ? 1d : frame.Speed;
            return true;
        }

        /// <summary>清空。</summary>
        public void Clear()
        {
            _frames.Clear();
        }
    }
}
