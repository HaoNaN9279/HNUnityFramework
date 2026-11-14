using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Rig;
using UnityEditor;
using UnityEngine;

namespace HN.Framework.Editor.Animation.Rig
{
    /// <summary>
    /// IK Rig 编辑窗口：编辑链与目标并校验（文档 16 的 Editor 部分）。
    /// </summary>
    public sealed class AnimationIKRigWindow : EditorWindow
    {
        private AnimationIKRigAsset _asset;
        private Vector2 _scroll;

        [MenuItem("HN/Framework/Animation/IK Rig 编辑")]
        public static void Open()
        {
            var window = GetWindow<AnimationIKRigWindow>("IK Rig");
            window.minSize = new Vector2(540f, 340f);
        }

        private void OnSelectionChange()
        {
            if (Selection.activeObject is AnimationIKRigAsset asset)
            {
                _asset = asset;
                Repaint();
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            _asset = (AnimationIKRigAsset)EditorGUILayout.ObjectField(_asset, typeof(AnimationIKRigAsset), false,
                GUILayout.Width(300f));
            if (GUILayout.Button("导出摘要", EditorStyles.toolbarButton, GUILayout.Width(80f)))
            {
                ExportSummary();
            }

            EditorGUILayout.EndHorizontal();

            if (_asset == null)
            {
                EditorGUILayout.HelpBox("选择一个 IK Rig 资产。", MessageType.Info);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawChains();
            DrawGoals();
            DrawValidation();
            EditorGUILayout.EndScrollView();
        }

        private void DrawChains()
        {
            EditorGUILayout.LabelField("IK 链", EditorStyles.boldLabel);
            IReadOnlyList<AnimationIKRigAsset.ChainEntry> chains = _asset.Chains;
            for (int i = 0; i < chains.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"[{i}] {chains[i].Name}", GUILayout.Width(120f));
                EditorGUILayout.LabelField($"bone {chains[i].StartBone}→{chains[i].EndBone}", GUILayout.Width(120f));
                EditorGUILayout.LabelField($"{chains[i].Solver} / {chains[i].Tier}", GUILayout.Width(160f));
                if (GUILayout.Button("删除", GUILayout.Width(48f)))
                {
                    Undo.RecordObject(_asset, "删除 IK 链");
                    _asset.RemoveChain(i);
                    EditorUtility.SetDirty(_asset);
                    break;
                }

                EditorGUILayout.EndHorizontal();
            }

            if (GUILayout.Button("添加链"))
            {
                Undo.RecordObject(_asset, "添加 IK 链");
                _asset.AddChain(new AnimationIKRigAsset.ChainEntry
                {
                    Name = "chain" + chains.Count,
                    StartBone = 0,
                    EndBone = 2,
                    Solver = IKSolverKind.TwoBone,
                    Tier = AnimationBoneLodTier.Core,
                    Required = false,
                    PoleVector = Vector3.forward,
                });
                EditorUtility.SetDirty(_asset);
            }
        }

        private void DrawGoals()
        {
            EditorGUILayout.LabelField("IK 目标", EditorStyles.boldLabel);
            IReadOnlyList<AnimationIKRigAsset.GoalEntry> goals = _asset.Goals;
            for (int i = 0; i < goals.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"[{i}] {goals[i].Name}", GUILayout.Width(120f));
                EditorGUILayout.LabelField($"chain {goals[i].ChainIndex}", GUILayout.Width(90f));
                EditorGUILayout.LabelField($"w={goals[i].Weight:F2}", GUILayout.Width(70f));
                if (GUILayout.Button("删除", GUILayout.Width(48f)))
                {
                    Undo.RecordObject(_asset, "删除 IK 目标");
                    _asset.RemoveGoal(i);
                    EditorUtility.SetDirty(_asset);
                    break;
                }

                EditorGUILayout.EndHorizontal();
            }

            if (GUILayout.Button("添加目标"))
            {
                Undo.RecordObject(_asset, "添加 IK 目标");
                _asset.AddGoal(new AnimationIKRigAsset.GoalEntry
                {
                    Name = "goal" + goals.Count,
                    ChainIndex = 0,
                    Weight = 1f,
                    DefaultPosition = Vector3.zero,
                });
                EditorUtility.SetDirty(_asset);
            }
        }

        private void DrawValidation()
        {
            List<string> problems = _asset.Validate();
            if (problems.Count == 0)
            {
                EditorGUILayout.HelpBox("校验通过。", MessageType.Info);
                return;
            }

            for (int i = 0; i < problems.Count; i++)
            {
                EditorGUILayout.HelpBox(problems[i], MessageType.Warning);
            }
        }

        private void ExportSummary()
        {
            IKRigDef rig = _asset.BuildRig();
            UnityEngine.Debug.Log($"[HN][Animation] IK Rig '{rig.Name}' 导出：{rig.Chains.Count} 条链，" +
                                  $"{rig.Goals.Count} 个目标，hash={rig.Hash}。");
        }
    }
}
