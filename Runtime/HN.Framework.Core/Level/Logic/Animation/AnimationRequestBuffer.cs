using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation
{
    /// <summary>
    /// 请求缓冲区（Layer3）：双缓冲结构。
    /// 业务代码在帧内任意时刻 <see cref="Submit"/>，动画层在 Tick 开始时 <see cref="Swap"/>，
    /// 保证同一帧内提交的请求不会被半途消费，从而获得稳定的帧内语义。
    /// </summary>
    public sealed class AnimationRequestBuffer
    {
        private readonly List<AnimationRequest> _pending = new List<AnimationRequest>();
        private readonly List<AnimationRequest> _processing = new List<AnimationRequest>();

        /// <summary>待处理（本帧新提交）的请求数量。</summary>
        public int PendingCount
        {
            get { return _pending.Count; }
        }

        /// <summary>当前帧正在处理的请求数量。</summary>
        public int ProcessingCount
        {
            get { return _processing.Count; }
        }

        /// <summary>
        /// 提交一条请求。
        /// </summary>
        /// <param name="request">请求内容。</param>
        public void Submit(in AnimationRequest request)
        {
            if (request.StateHash == AnimationHash.Empty)
            {
                return;
            }

            _pending.Add(request);
        }

        /// <summary>
        /// 双缓冲交换：把上一帧累积的请求转为本帧处理队列，并清空待处理队列。
        /// </summary>
        public void Swap()
        {
            var temp = _processing;
            _processing.Clear();
            _processing.AddRange(_pending);
            _pending.Clear();
            _pending.Capacity = System.Math.Max(_pending.Capacity, temp.Capacity);
        }

        /// <summary>
        /// 取出优先级最高的请求（同优先级取先提交者）。取出的请求会从处理队列移除。
        /// </summary>
        /// <param name="request">查找到的请求。</param>
        /// <returns>存在请求返回 <c>true</c>。</returns>
        public bool TryDequeueHighest(out AnimationRequest request)
        {
            if (_processing.Count == 0)
            {
                request = default;
                return false;
            }

            int bestIndex = 0;
            for (int i = 1; i < _processing.Count; i++)
            {
                if (_processing[i].Priority > _processing[bestIndex].Priority)
                {
                    bestIndex = i;
                }
            }

            request = _processing[bestIndex];
            _processing.RemoveAt(bestIndex);
            return true;
        }

        /// <summary>
        /// 查看优先级最高的请求但不移除。
        /// </summary>
        /// <param name="request">查找到的请求。</param>
        /// <returns>存在请求返回 <c>true</c>。</returns>
        public bool PeekHighest(out AnimationRequest request)
        {
            if (_processing.Count == 0)
            {
                request = default;
                return false;
            }

            int bestIndex = 0;
            for (int i = 1; i < _processing.Count; i++)
            {
                if (_processing[i].Priority > _processing[bestIndex].Priority)
                {
                    bestIndex = i;
                }
            }

            request = _processing[bestIndex];
            return true;
        }

        /// <summary>
        /// 丢弃所有未处理请求。
        /// </summary>
        public void Clear()
        {
            _pending.Clear();
            _processing.Clear();
        }
    }
}
