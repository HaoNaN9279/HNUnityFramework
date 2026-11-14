using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.ControlRig;
using UnityEngine;

namespace HN.Framework.Editor.Animation.ControlRig
{
    /// <summary>
    /// ControlRig 编辑资产（文档 21 的 Editor 部分）：保存可 Unity 序列化的控制点镜像，
    /// 导出为逻辑层 <see cref="ControlRigGraph"/>。
    /// </summary>
    /// <remarks>
    /// <see cref="ControlRigGraph"/> 及其控制点使用 <see cref="AnimationVector"/>（double）等逻辑层结构，
    /// 无法直接参与 Unity 序列化，因此编辑器侧保存 float 镜像。
    /// </remarks>
    [CreateAssetMenu(menuName = "HN/Animation/ControlRig 骨架", fileName = "AnimationControlRig")]
    public sealed class AnimationControlRigAsset : ScriptableObject
    {
        /// <summary>控制点镜像。</summary>
        [Serializable]
        public struct ControlEntry
        {
            public string Name;
            public int ParentIndex;
            public ControlSpace Space;
            public int BoneIndex;
            public Vector3 LocalPosition;
            public Vector3 LocalEulerAngles;
            public bool Visible;
        }

        [SerializeField] private string _rigId = "controlrig";
        [SerializeField] private List<ControlEntry> _controls = new List<ControlEntry>();

        /// <summary>图标识（导出时作为图 Id）。</summary>
        public string RigId
        {
            get => _rigId;
            set => _rigId = value;
        }

        /// <summary>控制点列表。</summary>
        public IReadOnlyList<ControlEntry> Controls => _controls;

        /// <summary>追加控制点。</summary>
        public void AddControl(ControlEntry entry)
        {
            _controls.Add(entry);
        }

        /// <summary>移除控制点；被移除项的子节点父索引置 -1。</summary>
        public bool RemoveControl(int index)
        {
            if (index < 0 || index >= _controls.Count)
            {
                return false;
            }

            _controls.RemoveAt(index);
            for (int i = 0; i < _controls.Count; i++)
            {
                ControlEntry entry = _controls[i];
                if (entry.ParentIndex == index)
                {
                    entry.ParentIndex = -1;
                }
                else if (entry.ParentIndex > index)
                {
                    entry.ParentIndex--;
                }

                _controls[i] = entry;
            }

            return true;
        }

        /// <summary>
        /// 导出为逻辑层图。控制点顺序即控制点索引顺序。
        /// </summary>
        public ControlRigGraph BuildGraph()
        {
            var graph = new ControlRigGraph(_rigId, name);
            for (int i = 0; i < _controls.Count; i++)
            {
                ControlEntry entry = _controls[i];
                graph.AddControl(new ControlRigControl
                {
                    Name = entry.Name,
                    ParentIndex = entry.ParentIndex,
                    Space = entry.Space,
                    BoneIndex = entry.BoneIndex,
                    LocalPosition = new AnimationVector(entry.LocalPosition.x, entry.LocalPosition.y,
                        entry.LocalPosition.z),
                    LocalRotation = ToQuaternion(Quaternion.Euler(entry.LocalEulerAngles)),
                    Visible = entry.Visible,
                });
            }

            return graph;
        }

        /// <summary>
        /// 校验控制点引用是否自洽。
        /// </summary>
        /// <returns>问题列表；为空表示通过。</returns>
        public List<string> Validate()
        {
            var problems = new List<string>();
            if (string.IsNullOrWhiteSpace(_rigId))
            {
                problems.Add("RigId 为空。");
            }

            for (int i = 0; i < _controls.Count; i++)
            {
                ControlEntry entry = _controls[i];
                if (string.IsNullOrWhiteSpace(entry.Name))
                {
                    problems.Add($"控制点 [{i}] 名称为空。");
                }

                if (entry.ParentIndex == i)
                {
                    problems.Add($"控制点 [{i}] 父级指向自身。");
                }
                else if (entry.ParentIndex < -1 || entry.ParentIndex >= _controls.Count)
                {
                    problems.Add($"控制点 [{i}] 父级索引 {entry.ParentIndex} 越界。");
                }

                for (int j = i + 1; j < _controls.Count; j++)
                {
                    if (_controls[j].Name == entry.Name)
                    {
                        problems.Add($"控制点名称重复：{entry.Name}。");
                    }
                }
            }

            return problems;
        }

        private static AnimationQuaternion ToQuaternion(Quaternion value)
        {
            return new AnimationQuaternion(value.x, value.y, value.z, value.w);
        }
    }
}
