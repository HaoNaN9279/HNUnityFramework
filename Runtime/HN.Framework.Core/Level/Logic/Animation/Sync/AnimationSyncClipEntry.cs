using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Sync
{
    /// <summary>
    /// 同步组定义：一组共享相位的状态（如 Walk / Run / Sprint，或左右脚转身）。
    /// </summary>
    public sealed class AnimationSyncGroupDef
    {
        /// <summary>同步组哈希。</summary>
        public int Hash;

        /// <summary>名称（仅调试用）。</summary>
        public string Name;

        /// <summary>Leader 状态哈希。0 表示组内第一个成员。</summary>
        public int LeaderStateHash;

        /// <summary>相位匹配模式。</summary>
        public AnimationSyncMatchMode Mode = AnimationSyncMatchMode.Predictive;

        /// <summary>匹配使用的语义标记。</summary>
        public AnimationSyncSemantic Semantic = AnimationSyncSemantic.FootPlantLeft;

        private readonly List<int> _members = new List<int>();

        /// <summary>成员状态哈希列表（只读）。</summary>
        public IReadOnlyList<int> Members
        {
            get { return _members; }
        }

        /// <summary>成员数量。</summary>
        public int Count
        {
            get { return _members.Count; }
        }

        /// <summary>
        /// 添加成员。重复或空哈希会被忽略。
        /// </summary>
        /// <param name="stateHash">状态哈希。</param>
        public void AddMember(int stateHash)
        {
            if (stateHash == AnimationHash.Empty || _members.Contains(stateHash))
            {
                return;
            }

            _members.Add(stateHash);
        }

        /// <summary>
        /// 是否为组内成员。
        /// </summary>
        /// <param name="stateHash">状态哈希。</param>
        public bool IsMember(int stateHash) => _members.Contains(stateHash);

        /// <summary>
        /// 取实际 Leader 状态哈希。
        /// </summary>
        public int ResolveLeader()
        {
            if (LeaderStateHash != AnimationHash.Empty && _members.Contains(LeaderStateHash))
            {
                return LeaderStateHash;
            }

            return _members.Count > 0 ? _members[0] : AnimationHash.Empty;
        }
    }

    /// <summary>
    /// 参与相位匹配的片段信息（时长 + 同步标记）。由状态机定义转换得到。
    /// </summary>
    public sealed class AnimationSyncClipEntry
    {
        /// <summary>状态哈希。</summary>
        public int StateHash;

        /// <summary>片段时长（秒）。</summary>
        public double Duration;

        /// <summary>是否循环。</summary>
        public bool Loop = true;

        /// <summary>同步标记（按时间升序）。</summary>
        public readonly List<AnimationSyncMarker> Markers = new List<AnimationSyncMarker>();

        /// <summary>
        /// 添加同步标记并保持时间升序。
        /// </summary>
        /// <param name="normalizedTime">归一化时间。</param>
        /// <param name="semantic">语义。</param>
        public void AddMarker(double normalizedTime, AnimationSyncSemantic semantic)
        {
            var marker = new AnimationSyncMarker { NormalizedTime = normalizedTime, Semantic = semantic };
            int index = 0;
            while (index < Markers.Count && Markers[index].NormalizedTime <= normalizedTime)
            {
                index++;
            }

            Markers.Insert(index, marker);
        }
    }
}
