using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Montage
{
    /// <summary>
    /// Montage 段落：非循环片段中的可寻址时间区间，支持段落衔接。
    /// </summary>
    public sealed class AnimationMontageSectionDef
    {
        /// <summary>段落名。</summary>
        public string Name;

        /// <summary>段落开始（归一化时间）。</summary>
        public double StartNormalizedTime;

        /// <summary>段落结束（归一化时间）。</summary>
        public double EndNormalizedTime = 1d;

        /// <summary>下一段落名。为空表示片段播放结束。</summary>
        public string NextSection;

        /// <summary>是否包含指定时间。</summary>
        public bool Contains(double normalizedTime)
        {
            return normalizedTime >= StartNormalizedTime && normalizedTime < EndNormalizedTime;
        }
    }

    /// <summary>
    /// Montage 通知（与帧事件同构，由逻辑层在该时间点发布）。
    /// </summary>
    public sealed class MontageNotify
    {
        /// <summary>触发时间（归一化）。</summary>
        public double NormalizedTime;

        /// <summary>事件哈希。</summary>
        public int EventHash;

        /// <summary>载荷（与帧事件的 <see cref="AnimationFrameEvent.Payload"/> 同构）。</summary>
        public string Payload;

        /// <summary>是否每次播放只触发一次。</summary>
        public bool OncePerPlay = true;
    }

    /// <summary>
    /// 打断规则：约束「何时可被打断」以及「谁来打断」。
    /// </summary>
    public sealed class MontageInterruptRule
    {
        /// <summary>允许打断的最小已播放比例。</summary>
        public double MinNormalizedTime;

        /// <summary>允许打断的最大已播放比例。</summary>
        public double MaxNormalizedTime = 1d;

        /// <summary>是否仅允许在段落边界打断。</summary>
        public bool SectionBoundaryOnly;

        /// <summary>允许打断者的最小优先级。</summary>
        public byte MinInterruptPriority = 1;

        /// <summary>
        /// 判断当前时刻能否被指定优先级的动作打断。
        /// </summary>
        /// <param name="normalizedTime">当前已播放比例。</param>
        /// <param name="priority">打断者优先级。</param>
        /// <param name="atSectionBoundary">当前是否处于段落边界。</param>
        public bool CanInterrupt(double normalizedTime, byte priority, bool atSectionBoundary)
        {
            if (priority < MinInterruptPriority)
            {
                return false;
            }

            if (SectionBoundaryOnly && !atSectionBoundary)
            {
                return false;
            }

            return normalizedTime >= MinNormalizedTime && normalizedTime <= MaxNormalizedTime;
        }

        /// <summary>默认规则（全程可被任意优先级打断）。</summary>
        public static MontageInterruptRule Default => new MontageInterruptRule();
    }

    /// <summary>
    /// Montage 定义：段落 + 通知 + 打断规则。
    /// </summary>
    public sealed class AnimationMontageDef
    {
        /// <summary>定义哈希。</summary>
        public int Hash;

        /// <summary>名称（调试用）。</summary>
        public string Name;

        /// <summary>片段时长（秒）。</summary>
        public double Duration = 1d;

        /// <summary>占用的槽位类型。</summary>
        public AnimationMontageSlot Slot = AnimationMontageSlot.FullBody;

        /// <summary>优先级，数值越大越优先。</summary>
        public byte Priority;

        /// <summary>骨骼遮罩 Id，0 表示全身。</summary>
        public int MaskId;

        /// <summary>是否循环（绝大多数 Montage 不循环）。</summary>
        public bool Loop;

        /// <summary>淡入时长（秒）。</summary>
        public double BlendInTime = 0.1d;

        /// <summary>淡出时长（秒）。</summary>
        public double BlendOutTime = 0.1d;

        /// <summary>段落列表。</summary>
        public readonly List<AnimationMontageSectionDef> Sections = new List<AnimationMontageSectionDef>();

        /// <summary>通知列表（按时间升序）。</summary>
        public readonly List<MontageNotify> Notifies = new List<MontageNotify>();

        /// <summary>打断规则。</summary>
        public MontageInterruptRule InterruptRule = new MontageInterruptRule();

        /// <summary>
        /// 添加段落。
        /// </summary>
        public void AddSection(string name, double startNormalizedTime, double endNormalizedTime, string nextSection = null)
        {
            Sections.Add(new AnimationMontageSectionDef
            {
                Name = name,
                StartNormalizedTime = startNormalizedTime,
                EndNormalizedTime = endNormalizedTime,
                NextSection = nextSection,
            });
        }

        /// <summary>
        /// 添加通知并保持时间升序。
        /// </summary>
        public void AddNotify(double normalizedTime, int eventHash, string payload = null, bool oncePerPlay = true)
        {
            var notify = new MontageNotify
            {
                NormalizedTime = normalizedTime,
                EventHash = eventHash,
                Payload = payload,
                OncePerPlay = oncePerPlay,
            };

            int index = 0;
            while (index < Notifies.Count && Notifies[index].NormalizedTime <= normalizedTime)
            {
                index++;
            }

            Notifies.Insert(index, notify);
        }

        /// <summary>
        /// 按名称查找段落索引。
        /// </summary>
        public int IndexOfSection(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return -1;
            }

            for (int i = 0; i < Sections.Count; i++)
            {
                if (Sections[i].Name == name)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// 查找包含指定时间的段落索引。
        /// </summary>
        public int IndexOfSectionAt(double normalizedTime)
        {
            int last = -1;
            for (int i = 0; i < Sections.Count; i++)
            {
                if (Sections[i].StartNormalizedTime <= normalizedTime)
                {
                    last = i;
                }

                if (Sections[i].Contains(normalizedTime))
                {
                    return i;
                }
            }

            return last;
        }
    }
}
