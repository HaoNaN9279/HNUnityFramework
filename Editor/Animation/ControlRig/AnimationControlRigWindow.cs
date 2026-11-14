using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation.ControlRig;
using UnityEditor;
using UnityEngine;

namespace HN.Framework.Editor.Animation.ControlRig
{
    /// <summary>
    /// ControlRig 编辑窗口：编辑控制点层级并导出/校验逻辑层图（文档 21）。
    /// </summary>
    public sealed class AnimationControlRigWindow : EditorWindow
    {
        private AnimationControlRigAsset _asset;
        private Vector2 _scroll;
        private string _lastReport = string.Empty;

        [MenuItem("HN/Framework/Animation/ControlRig 编辑")]
        public static void Open()
        {
            var window = GetWindow<AnimationControlRigWindow>("ControlRig");
            window.minSize = new Vector2(520f, 320f);
        }

        private void OnSelectionChange()
        {
            if (Selection.activeObject is AnimationControlRigAsset asset)
            {
                _asset = asset;
                Repaint();
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            _asset = (AnimationControlRigAsset)EditorGUILayout.ObjectField(_asset, typeof(AnimationControlRigAsset),
                false, GUILayout.Width(300f));
            if (GUILayout.Button("生成到场景", EditorStyles.toolbarButton, GUILayout.Width(96f)))
            {
                BuildIntoScene();
            }

            EditorGUILayout.EndHorizontal();

            if (_asset == null)
            {
                EditorGUILayout.HelpBox("选择一个 ControlRig 资产。", MessageType.Info);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUI.BeginChangeCheck();
            string rigId = EditorGUILayout.TextField("RigId", _asset.RigId);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_asset, "修改 ControlRig Id");
                _asset.RigId = rigId;
                EditorUtility.SetDirty(_asset);
            }

            DrawControls();
            DrawValidation();
            EditorGUILayout.EndScrollView();
        }

        private void DrawControls()
        {
            EditorGUILayout.LabelField("控制点", EditorStyles.boldLabel);
            IReadOnlyList<AnimationControlRigAsset.ControlEntry> controls = _asset.Controls;
            for (int i = 0; i < controls.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"[{i}]", GUILayout.Width(32f));
                EditorGUILayout.LabelField($"{controls[i].Name}  parent={controls[i].ParentIndex}  " +
                                           $"space={controls[i].Space}  bone={controls[i].BoneIndex}");
                if (GUILayout.Button("删除", GUILayout.Width(48f)))
                {
                    Undo.RecordObject(_asset, "删除控制点");
                    _asset.RemoveControl(i);
                    EditorUtility.SetDirty(_asset);
                    break;
                }

                EditorGUILayout.EndHorizontal();
            }

            if (GUILayout.Button("添加控制点"))
            {
                Undo.RecordObject(_asset, "添加控制点");
                _asset.AddControl(new AnimationControlRigAsset.ControlEntry
                {
                    Name = "control" + controls.Count,
                    ParentIndex = -1,
                    Space = ControlSpace.World,
                    BoneIndex = -1,
                    LocalPosition = Vector3.zero,
                    LocalEulerAngles = Vector3.zero,
                    Visible = true,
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
            }
            else
            {
                for (int i = 0; i < problems.Count; i++)
                {
                    EditorGUILayout.HelpBox(problems[i], MessageType.Warning);
                }
            }

            if (!string.IsNullOrEmpty(_lastReport))
            {
                EditorGUILayout.HelpBox(_lastReport, MessageType.None);
            }
        }

        private void BuildIntoScene()
        {
            ControlRigGraph graph = _asset.BuildGraph();
            var go = new GameObject(_asset.name + " (ControlRig)");
            Undo.RegisterCreatedObjectUndo(go, "生成 ControlRig");

            int count = 0;
            for (int i = 0; i < graph.Controls.Count; i++)
            {
                ControlRigControl control = graph.Controls[i];
                var controlObject = new GameObject(control.Name);
                Undo.RegisterCreatedObjectUndo(controlObject, "生成 ControlRig 控制点");
                Transform parent = control.ParentIndex >= 0 && control.ParentIndex < i
                    ? go.transform.Find(graph.Controls[control.ParentIndex].Name)
                    : null;
                controlObject.transform.SetParent(parent != null ? parent : go.transform, false);
                controlObject.transform.localPosition = new Vector3((float)control.LocalPosition.X,
                    (float)control.LocalPosition.Y, (float)control.LocalPosition.Z);
                controlObject.transform.localRotation = new Quaternion((float)control.LocalRotation.X,
                    (float)control.LocalRotation.Y, (float)control.LocalRotation.Z, (float)control.LocalRotation.W);
                count++;
            }

            _lastReport = $"已生成 {count} 个控制点（图 Id={graph.Id}）。";
        }
    }
}
