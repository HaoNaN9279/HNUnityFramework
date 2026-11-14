using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Montage
{
    /// <summary>
    /// Montage 运行时播放器：推进时间、跨段落、发布通知、处理打断判定。
    /// </summary>
    public sealed class AnimationMontagePlayer
    {
        private int _sectionIndex = -1;

        /// <summary>当前定义。</summary>
        public AnimationMontageDef Def { get; private set; }

        /// <summary>当前归一化时间 [0,1]。</summary>
        public double NormalizedTime { get; private set; }

        /// <summary>当前权重（淡入淡出用）。</summary>
        public double Weight { get; private set; }

        /// <summary>是否正在播放。</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>是否已播放结束。</summary>
        public bool IsFinished { get; private set; }

        /// <summary>当前段落索引，-1 表示未指定。</summary>
        public int SectionIndex
        {
            get { return _sectionIndex; }
        }

        /// <summary>当前段落名，无段落时为空字符串。</summary>
        public string SectionName
        {
            get
            {
                if (Def == null || _sectionIndex < 0 || _sectionIndex >= Def.Sections.Count)
                {
                    return string.Empty;
                }

                return Def.Sections[_sectionIndex].Name;
            }
        }

        /// <summary>当前播放时间（秒）。</summary>
        public double Time
        {
            get { return Def == null ? 0d : NormalizedTime * Def.Duration; }
        }

        /// <summary>已播放比例，等价于 <see cref="NormalizedTime"/>。</summary>
        public double Progress
        {
            get { return NormalizedTime; }
        }

        /// <summary>
        /// 开始播放一个 Montage。
        /// </summary>
        /// <param name="def">定义。</param>
        /// <param name="sectionName">起始段落名，null 表示从头播放。</param>
        /// <param name="normalizedTime">起始归一化时间。</param>
        public void Play(AnimationMontageDef def, string sectionName = null, double normalizedTime = 0d)
        {
            Def = def;
            IsPlaying = def != null;
            IsFinished = false;
            Weight = def == null || def.BlendInTime <= 0d ? 1d : 0d;
            _sectionIndex = def == null ? -1 : def.IndexOfSection(sectionName);

            // 未指定段落时默认从第一个段落开始，否则段位推进逻辑永远不会启用。
            if (_sectionIndex < 0 && def != null && def.Sections.Count > 0 && string.IsNullOrEmpty(sectionName))
            {
                _sectionIndex = 0;
            }

            if (_sectionIndex >= 0)
            {
                NormalizedTime = normalizedTime > 0d ? normalizedTime : def.Sections[_sectionIndex].StartNormalizedTime;
            }
            else
            {
                NormalizedTime = normalizedTime < 0d ? 0d : (normalizedTime > 1d ? 1d : normalizedTime);
            }
        }

        /// <summary>
        /// 跳转到指定段落。
        /// </summary>
        /// <param name="sectionName">段落名。</param>
        public bool JumpToSection(string sectionName)
        {
            if (Def == null)
            {
                return false;
            }

            int index = Def.IndexOfSection(sectionName);
            if (index < 0)
            {
                return false;
            }

            _sectionIndex = index;
            NormalizedTime = Def.Sections[index].StartNormalizedTime;
            IsFinished = false;
            return true;
        }

        /// <summary>
        /// 推进播放。
        /// </summary>
        /// <param name="deltaTime">帧间隔（秒）。</param>
        /// <param name="events">收集本帧跨越的通知。</param>
        /// <returns>是否在本次推进中播放结束。</returns>
        public bool Tick(double deltaTime, List<AnimationFrameEvent> events)
        {
            if (!IsPlaying || Def == null || deltaTime <= 0d)
            {
                return false;
            }

            double previous = NormalizedTime;
            if (Def.BlendInTime > 0d)
            {
                Weight += deltaTime / Def.BlendInTime;
                if (Weight > 1d)
                {
                    Weight = 1d;
                }
            }
            else
            {
                Weight = 1d;
            }

            double duration = Def.Duration > 0d ? Def.Duration : 1d;
            double advance = deltaTime / duration;
            NormalizedTime += advance;

            bool crossedEnd = false;
            if (NormalizedTime >= 1d)
            {
                if (Def.Loop)
                {
                    NormalizedTime -= 1d;
                }
                else
                {
                    NormalizedTime = 1d;
                    crossedEnd = true;
                }
            }

            CollectNotifies(previous, NormalizedTime, crossedEnd, events);

            if (_sectionIndex >= 0 && Def.Sections[_sectionIndex].EndNormalizedTime <= NormalizedTime)
            {
                AdvanceSection();
            }

            if (crossedEnd)
            {
                IsPlaying = false;
                IsFinished = true;
                _sectionIndex = -1;
            }

            return IsFinished;
        }

        private void AdvanceSection()
        {
            AnimationMontageSectionDef section = Def.Sections[_sectionIndex];
            int next = Def.IndexOfSection(section.NextSection);
            if (next >= 0)
            {
                _sectionIndex = next;
                return;
            }

            _sectionIndex = -1;
        }

        private void CollectNotifies(double previous, double current, bool crossedEnd, List<AnimationFrameEvent> events)
        {
            if (events == null || Def.Notifies.Count == 0)
            {
                return;
            }

            for (int i = 0; i < Def.Notifies.Count; i++)
            {
                MontageNotify notify = Def.Notifies[i];
                bool crossed;
                if (current >= previous)
                {
                    crossed = notify.NormalizedTime > previous && notify.NormalizedTime <= current;
                }
                else
                {
                    // 回绕：跨越 1 与 0
                    crossed = notify.NormalizedTime > previous || notify.NormalizedTime <= current;
                }

                if (crossedEnd && notify.NormalizedTime > current && notify.NormalizedTime <= 1d)
                {
                    crossed = true;
                }

                if (!crossed)
                {
                    continue;
                }

                events.Add(new AnimationFrameEvent
                {
                    EventHash = notify.EventHash,
                    Payload = notify.Payload,
                    NormalizedTime = notify.NormalizedTime,
                    StateHash = Def.Hash,
                });
            }
        }

        /// <summary>
        /// 判断当前能否被指定优先级的动作打断。
        /// </summary>
        /// <param name="priority">打断者优先级。</param>
        /// <param name="atSectionBoundary">是否处于段落边界。</param>
        public bool CanBeInterrupted(byte priority, bool atSectionBoundary)
        {
            if (!IsPlaying || Def == null)
            {
                return true;
            }

            return Def.InterruptRule == null || Def.InterruptRule.CanInterrupt(NormalizedTime, priority, atSectionBoundary);
        }

        /// <summary>
        /// 立即停止并清空。
        /// </summary>
        public void Stop()
        {
            if (Def == null)
            {
                return;
            }

            double fade = Def.BlendOutTime > 0d ? Def.BlendOutTime : 0d;
            if (fade <= 0d || Weight <= 0d)
            {
                Reset();
                return;
            }

            // 淡出：保留播放状态用于权重过渡，由调用方在 Tick 中自然衰减
            IsPlaying = false;
            IsFinished = true;
        }

        /// <summary>
        /// 完全重置。
        /// </summary>
        public void Reset()
        {
            Def = null;
            NormalizedTime = 0d;
            Weight = 0d;
            IsPlaying = false;
            IsFinished = false;
            _sectionIndex = -1;
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return $"Montage({Def?.Name ?? "none"}, {NormalizedTime:0.##}, w={Weight:0.##}, playing={IsPlaying})";
        }
    }
}
