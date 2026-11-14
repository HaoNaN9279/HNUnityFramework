using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Rig;
using UnityEngine;

namespace HN.Framework.Editor.Animation.Rig
{
    /// <summary>
    /// IK Rig 编辑资产（文档 16 的 Editor 部分）：保存链与目标的 float 镜像，导出为 <see cref="IKRigDef"/>。
    /// </summary>
    [CreateAssetMenu(menuName = "HN/Animation/IK Rig", fileName = "AnimationIKRig")]
    public sealed class AnimationIKRigAsset : ScriptableObject
    {
        /// <summary>IK 链镜像。</summary>
        [Serializable]
        public struct ChainEntry
        {
            public string Name;
            public int StartBone;
            public int EndBone;
            public IKSolverKind Solver;
            public AnimationBoneLodTier Tier;
            public bool Required;
            public Vector3 PoleVector;
        }

        /// <summary>IK 目标镜像。</summary>
        [Serializable]
        public struct GoalEntry
        {
            public string Name;
            public int ChainIndex;
            [Range(0f, 1f)] public float Weight;
            public Vector3 DefaultPosition;
        }

        [SerializeField] private List<ChainEntry> _chains = new List<ChainEntry>();
        [SerializeField] private List<GoalEntry> _goals = new List<GoalEntry>();

        /// <summary>IK 链列表。</summary>
        public IReadOnlyList<ChainEntry> Chains => _chains;

        /// <summary>IK 目标列表。</summary>
        public IReadOnlyList<GoalEntry> Goals => _goals;

        /// <summary>追加链。</summary>
        public void AddChain(ChainEntry entry)
        {
            _chains.Add(entry);
        }

        /// <summary>移除链；指向该链的目标链索引退回 0。</summary>
        public bool RemoveChain(int index)
        {
            if (index < 0 || index >= _chains.Count)
            {
                return false;
            }

            _chains.RemoveAt(index);
            for (int i = 0; i < _goals.Count; i++)
            {
                GoalEntry goal = _goals[i];
                if (goal.ChainIndex == index)
                {
                    goal.ChainIndex = 0;
                }
                else if (goal.ChainIndex > index)
                {
                    goal.ChainIndex--;
                }

                _goals[i] = goal;
            }

            return true;
        }

        /// <summary>追加目标。</summary>
        public void AddGoal(GoalEntry entry)
        {
            _goals.Add(entry);
        }

        /// <summary>移除目标。</summary>
        public bool RemoveGoal(int index)
        {
            if (index < 0 || index >= _goals.Count)
            {
                return false;
            }

            _goals.RemoveAt(index);
            return true;
        }

        /// <summary>
        /// 导出为逻辑层 IK Rig。
        /// </summary>
        public IKRigDef BuildRig()
        {
            var rig = new IKRigDef
            {
                Hash = AnimationHash.Compute(name),
                Name = name,
            };

            for (int i = 0; i < _chains.Count; i++)
            {
                ChainEntry entry = _chains[i];
                rig.Chains.Add(new IKChainDef
                {
                    Name = entry.Name,
                    StartBone = entry.StartBone,
                    EndBone = entry.EndBone,
                    Solver = entry.Solver,
                    Tier = entry.Tier,
                    Required = entry.Required,
                    PoleVector = new AnimationVector(entry.PoleVector.x, entry.PoleVector.y, entry.PoleVector.z),
                });
            }

            for (int i = 0; i < _goals.Count; i++)
            {
                GoalEntry entry = _goals[i];
                rig.Goals.Add(new IKGoalDef
                {
                    Hash = AnimationHash.Compute(entry.Name),
                    ChainIndex = entry.ChainIndex,
                    Weight = entry.Weight,
                    DefaultPosition = new AnimationVector(entry.DefaultPosition.x, entry.DefaultPosition.y,
                        entry.DefaultPosition.z),
                });
            }

            return rig;
        }

        /// <summary>
        /// 校验链/目标引用与取值。
        /// </summary>
        /// <returns>问题列表；为空表示通过。</returns>
        public List<string> Validate()
        {
            var problems = new List<string>();
            for (int i = 0; i < _chains.Count; i++)
            {
                ChainEntry chain = _chains[i];
                if (string.IsNullOrWhiteSpace(chain.Name))
                {
                    problems.Add($"链 [{i}] 名称为空。");
                }

                if (chain.EndBone < chain.StartBone)
                {
                    problems.Add($"链 [{i}] 结束骨骼 {chain.EndBone} 小于起始骨骼 {chain.StartBone}。");
                }

                if (chain.Solver == IKSolverKind.TwoBone && chain.EndBone - chain.StartBone != 2)
                {
                    problems.Add($"链 [{i}] 使用 TwoBone 解算器，但骨骼跨度为 {chain.EndBone - chain.StartBone}（应为 2）。");
                }

                for (int j = i + 1; j < _chains.Count; j++)
                {
                    if (_chains[j].Name == chain.Name)
                    {
                        problems.Add($"链名称重复：{chain.Name}。");
                    }
                }
            }

            for (int i = 0; i < _goals.Count; i++)
            {
                GoalEntry goal = _goals[i];
                if (string.IsNullOrWhiteSpace(goal.Name))
                {
                    problems.Add($"目标 [{i}] 名称为空。");
                }

                if (goal.ChainIndex < 0 || goal.ChainIndex >= Mathf.Max(1, _chains.Count))
                {
                    problems.Add($"目标 [{i}] 链索引 {goal.ChainIndex} 越界。");
                }
            }

            return problems;
        }
    }
}
