using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Montage;
using HN.Framework.Core.Level.Logic.Animation.Sync;
using HN.Framework.Core.Level.Logic.Animation.Warping;
using UnityEngine;

namespace HN.Framework.Editor.Animation.Timeline
{
    /// <summary>
    /// 动画时间轴标注资产：在同一份数据上标注 sync marker（文档 13）、montage 通知（文档 15）
    /// 与 motion warping 窗口（文档 14），并可导出为对应的逻辑层定义。
    /// </summary>
    /// <remarks>
    /// 逻辑层定义（<see cref="AnimationMontageDef"/> 等）使用只读集合，无法直接参与 Unity 序列化，
    /// 因此编辑器侧保存一份可序列化镜像，导出时再转换为运行时定义。
    /// </remarks>
    [CreateAssetMenu(menuName = "HN/Animation/时间轴标注", fileName = "AnimationTimeline")]
    public sealed class AnimationTimelineAnnotationAsset : ScriptableObject
    {
        /// <summary>同步标记标注。</summary>
        [Serializable]
        public struct MarkerEntry
        {
            public string Name;
            [Range(0f, 1f)] public float NormalizedTime;
            public AnimationSyncSemantic Semantic;
        }

        /// <summary>Montage 通知标注。</summary>
        [Serializable]
        public struct NotifyEntry
        {
            public string EventName;
            [Range(0f, 1f)] public float NormalizedTime;
            public string Payload;
            public bool OncePerPlay;
        }

        /// <summary>Warp 窗口标注。</summary>
        [Serializable]
        public struct WarpWindowEntry
        {
            [Range(0f, 1f)] public float StartNormalizedTime;
            [Range(0f, 1f)] public float EndNormalizedTime;
            public AnimationWarpType Type;
        }

        [SerializeField] private string _stateName = "state";
        [SerializeField] private List<MarkerEntry> _markers = new List<MarkerEntry>();
        [SerializeField] private List<NotifyEntry> _notifies = new List<NotifyEntry>();
        [SerializeField] private List<WarpWindowEntry> _warpWindows = new List<WarpWindowEntry>();

        /// <summary>所属动画状态名（导出时用于生成哈希）。</summary>
        public string StateName
        {
            get => _stateName;
            set => _stateName = value;
        }

        /// <summary>同步标记列表。</summary>
        public IReadOnlyList<MarkerEntry> Markers => _markers;

        /// <summary>Montage 通知列表。</summary>
        public IReadOnlyList<NotifyEntry> Notifies => _notifies;

        /// <summary>Warp 窗口列表。</summary>
        public IReadOnlyList<WarpWindowEntry> WarpWindows => _warpWindows;

        /// <summary>追加同步标记。</summary>
        public void AddMarker(string name, double normalizedTime, AnimationSyncSemantic semantic)
        {
            _markers.Add(new MarkerEntry
            {
                Name = name,
                NormalizedTime = (float)normalizedTime,
                Semantic = semantic,
            });
        }

        /// <summary>移除同步标记。</summary>
        public bool RemoveMarker(int index)
        {
            if (index < 0 || index >= _markers.Count)
            {
                return false;
            }

            _markers.RemoveAt(index);
            return true;
        }

        /// <summary>追加 Montage 通知。</summary>
        public void AddNotify(string eventName, double normalizedTime, string payload = null, bool oncePerPlay = true)
        {
            _notifies.Add(new NotifyEntry
            {
                EventName = eventName,
                NormalizedTime = (float)normalizedTime,
                Payload = payload,
                OncePerPlay = oncePerPlay,
            });
        }

        /// <summary>移除 Montage 通知。</summary>
        public bool RemoveNotify(int index)
        {
            if (index < 0 || index >= _notifies.Count)
            {
                return false;
            }

            _notifies.RemoveAt(index);
            return true;
        }

        /// <summary>追加 warp 窗口。</summary>
        public void AddWarpWindow(double startNormalizedTime, double endNormalizedTime,
            AnimationWarpType type = AnimationWarpType.Combined)
        {
            _warpWindows.Add(new WarpWindowEntry
            {
                StartNormalizedTime = (float)startNormalizedTime,
                EndNormalizedTime = (float)endNormalizedTime,
                Type = type,
            });
        }

        /// <summary>移除 warp 窗口。</summary>
        public bool RemoveWarpWindow(int index)
        {
            if (index < 0 || index >= _warpWindows.Count)
            {
                return false;
            }

            _warpWindows.RemoveAt(index);
            return true;
        }

        /// <summary>
        /// 导出为 sync 片段（文档 13）。标记按时间升序写入。
        /// </summary>
        public AnimationSyncClipEntry BuildSyncEntry(double duration, bool loop = true)
        {
            var entry = new AnimationSyncClipEntry
            {
                StateHash = AnimationHash.Compute(_stateName),
                Duration = duration,
                Loop = loop,
            };

            var sorted = new List<MarkerEntry>(_markers);
            sorted.Sort((a, b) => a.NormalizedTime.CompareTo(b.NormalizedTime));
            for (int i = 0; i < sorted.Count; i++)
            {
                entry.AddMarker(sorted[i].NormalizedTime, sorted[i].Semantic);
            }

            return entry;
        }

        /// <summary>
        /// 导出为 Montage 定义（文档 15）。通知按时间升序写入。
        /// </summary>
        public AnimationMontageDef BuildMontageDef(double duration, AnimationMontageSlot slot = AnimationMontageSlot.FullBody,
            byte priority = 0, int maskId = 0, bool loop = false)
        {
            var montage = new AnimationMontageDef
            {
                Hash = AnimationHash.Compute(_stateName),
                Name = _stateName,
                Duration = duration,
                Slot = slot,
                Priority = priority,
                MaskId = maskId,
                Loop = loop,
            };

            var sorted = new List<NotifyEntry>(_notifies);
            sorted.Sort((a, b) => a.NormalizedTime.CompareTo(b.NormalizedTime));
            for (int i = 0; i < sorted.Count; i++)
            {
                NotifyEntry notify = sorted[i];
                montage.AddNotify(notify.NormalizedTime, AnimationHash.Compute(notify.EventName), notify.Payload,
                    notify.OncePerPlay);
            }

            return montage;
        }

        /// <summary>
        /// 导出为 Motion Warping 定义（文档 14）。窗口按开始时间升序写入。
        /// </summary>
        public MotionWarpingDef BuildWarpingDef()
        {
            var def = new MotionWarpingDef
            {
                Hash = AnimationHash.Compute(_stateName + ".warping"),
                Name = _stateName + ".warping",
            };

            var sorted = new List<WarpWindowEntry>(_warpWindows);
            sorted.Sort((a, b) => a.StartNormalizedTime.CompareTo(b.StartNormalizedTime));
            for (int i = 0; i < sorted.Count; i++)
            {
                def.AddWindow(sorted[i].StartNormalizedTime, sorted[i].EndNormalizedTime, sorted[i].Type);
            }

            return def;
        }

        /// <summary>
        /// 校验标注是否自洽（时间范围、顺序、窗口长度、重复标记）。
        /// </summary>
        /// <returns>问题描述列表；为空表示通过。</returns>
        public List<string> Validate()
        {
            var problems = new List<string>();
            if (string.IsNullOrWhiteSpace(_stateName))
            {
                problems.Add("状态名为空：导出时会生成空哈希。");
            }

            ValidateTime(problems, "sync marker", _markers.Count, i => _markers[i].NormalizedTime);
            ValidateTime(problems, "montage 通知", _notifies.Count, i => _notifies[i].NormalizedTime);

            for (int i = 0; i < _markers.Count; i++)
            {
                for (int j = i + 1; j < _markers.Count; j++)
                {
                    if (Mathf.Approximately(_markers[i].NormalizedTime, _markers[j].NormalizedTime) &&
                        _markers[i].Semantic == _markers[j].Semantic)
                    {
                        problems.Add($"sync marker 重复：同一语义在 {_markers[i].NormalizedTime:F3} 出现多次。");
                    }
                }
            }

            for (int i = 0; i < _warpWindows.Count; i++)
            {
                WarpWindowEntry window = _warpWindows[i];
                if (window.StartNormalizedTime < 0f || window.EndNormalizedTime > 1f)
                {
                    problems.Add($"warp 窗口 [{i}] 超出 [0,1]。");
                }

                if (window.EndNormalizedTime <= window.StartNormalizedTime)
                {
                    problems.Add($"warp 窗口 [{i}] 结束时间必须大于开始时间。");
                }

                for (int j = i + 1; j < _warpWindows.Count; j++)
                {
                    if (window.StartNormalizedTime < _warpWindows[j].EndNormalizedTime &&
                        _warpWindows[j].StartNormalizedTime < window.EndNormalizedTime)
                    {
                        problems.Add($"warp 窗口 [{i}] 与 [{j}] 重叠。");
                    }
                }
            }

            return problems;
        }

        private static void ValidateTime(List<string> problems, string label, int count, Func<int, float> timeAt)
        {
            for (int i = 0; i < count; i++)
            {
                float time = timeAt(i);
                if (time < 0f || time > 1f)
                {
                    problems.Add($"{label} [{i}] 时间 {time:F3} 超出 [0,1]。");
                }
            }
        }
    }
}
