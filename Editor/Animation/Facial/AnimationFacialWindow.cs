using HN.Framework.Core.Level.Logic.Animation.Facial;
using HN.Framework.Editor.Animation.Facial;
using UnityEditor;
using UnityEngine;

namespace HN.Framework.Editor.Animation.Facial
{
    /// <summary>
    /// 面部配置窗口：编辑表情、viseme 映射与音频标注。
    /// </summary>
    public sealed class AnimationFacialWindow : EditorWindow
    {
        private AnimationFacialProfile _profile;
        private Vector2 _scroll;
        private string[] _blendShapeNames = System.Array.Empty<string>();
        private int _blendShapeCount;

        [MenuItem("HN/Framework/Animation/面部配置")]
        private static void Open()
        {
            GetWindow<AnimationFacialWindow>("面部配置").Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal();
            _profile = (AnimationFacialProfile)EditorGUILayout.ObjectField(
                "配置资产", _profile, typeof(AnimationFacialProfile), false);
            if (GUILayout.Button("新建", GUILayout.Width(60f)))
            {
                Create();
            }

            using (new EditorGUI.DisabledScope(_profile == null))
            {
                if (GUILayout.Button("定位", GUILayout.Width(60f)))
                {
                    Selection.activeObject = _profile;
                }
            }

            EditorGUILayout.EndHorizontal();

            if (_profile == null)
            {
                EditorGUILayout.HelpBox("请选择或新建一个面部配置资产。", MessageType.Info);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawRig();
            DrawExpressions();
            DrawVisemes();
            DrawAnnotations();
            DrawValidation();
            EditorGUILayout.EndScrollView();
        }

        private void Create()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "新建面部配置", "AnimationFacialProfile", "asset", "选择保存路径");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var asset = CreateInstance<AnimationFacialProfile>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            _profile = asset;
            Selection.activeObject = asset;
        }

        private void DrawRig()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Rig", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            string rigName = EditorGUILayout.TextField("名称", _profile.RigName);
            SkinnedMeshRenderer renderer = (SkinnedMeshRenderer)EditorGUILayout.ObjectField(
                "目标渲染器", FindRenderer(), typeof(SkinnedMeshRenderer), true);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_profile, "修改面部配置");
                _profile.RigName = rigName;
                EditorUtility.SetDirty(_profile);
            }

            if (renderer != null && renderer.sharedMesh != null)
            {
                _blendShapeCount = renderer.sharedMesh.blendShapeCount;
                if (_blendShapeNames.Length != _blendShapeCount)
                {
                    _blendShapeNames = new string[_blendShapeCount];
                    for (int i = 0; i < _blendShapeCount; i++)
                    {
                        _blendShapeNames[i] = renderer.sharedMesh.GetBlendShapeName(i);
                    }
                }

                EditorGUILayout.LabelField("BlendShape 数量", _blendShapeCount.ToString());
            }
        }

        private SkinnedMeshRenderer _renderer;

        private SkinnedMeshRenderer FindRenderer() => _renderer;

        private void DrawExpressions()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("表情", EditorStyles.boldLabel);
            for (int i = 0; i < _profile.Expressions.Count; i++)
            {
                AnimationFacialProfile.ExpressionEntry entry = _profile.Expressions[i];
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"#{i}", GUILayout.Width(28f));
                string name = EditorGUILayout.TextField(entry.Name);
                if (!string.Equals(name, entry.Name))
                {
                    Undo.RecordObject(_profile, "修改表情名");
                    entry.Name = name;
                    EditorUtility.SetDirty(_profile);
                }

                if (GUILayout.Button("删除", GUILayout.Width(52f)))
                {
                    Undo.RecordObject(_profile, "删除表情");
                    _profile.RemoveExpression(i);
                    EditorUtility.SetDirty(_profile);
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    break;
                }

                EditorGUILayout.EndHorizontal();
                DrawWeights(entry);
                EditorGUILayout.EndVertical();
            }

            if (GUILayout.Button("添加表情"))
            {
                Undo.RecordObject(_profile, "添加表情");
                _profile.AddExpression("NewExpression");
                EditorUtility.SetDirty(_profile);
            }
        }

        private void DrawWeights(AnimationFacialProfile.ExpressionEntry entry)
        {
            if (_blendShapeNames.Length == 0)
            {
                EditorGUILayout.HelpBox("指定一个带 BlendShape 的渲染器后可编辑权重。", MessageType.None);
                return;
            }

            for (int k = 0; k < entry.BlendShapeNames.Length; k++)
            {
                int selected = System.Array.IndexOf(_blendShapeNames, entry.BlendShapeNames[k]);
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.BeginHorizontal();
                selected = EditorGUILayout.Popup(selected < 0 ? 0 : selected, _blendShapeNames);
                float weight = EditorGUILayout.Slider(entry.Weights[k], 0f, 1f);
                EditorGUILayout.EndHorizontal();
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(_profile, "修改表情权重");
                    entry.BlendShapeNames[k] = _blendShapeNames[selected];
                    entry.Weights[k] = weight;
                    EditorUtility.SetDirty(_profile);
                }
            }
        }

        private void DrawVisemes()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Viseme 映射", EditorStyles.boldLabel);
            for (int i = 0; i < _profile.Visemes.Count; i++)
            {
                AnimationFacialProfile.VisemeEntry entry = _profile.Visemes[i];
                EditorGUILayout.BeginHorizontal();
                var viseme = (Viseme)EditorGUILayout.EnumPopup(entry.Viseme);
                string shape = EditorGUILayout.TextField(entry.BlendShapeName);
                float weight = EditorGUILayout.Slider(entry.Weight, 0f, 1f);
                if (viseme != entry.Viseme || shape != entry.BlendShapeName ||
                    !Mathf.Approximately(weight, entry.Weight))
                {
                    Undo.RecordObject(_profile, "修改 viseme 映射");
                    entry.Viseme = viseme;
                    entry.BlendShapeName = shape;
                    entry.Weight = weight;
                    EditorUtility.SetDirty(_profile);
                }

                EditorGUILayout.EndHorizontal();
            }

            if (GUILayout.Button("添加 viseme"))
            {
                Undo.RecordObject(_profile, "添加 viseme");
                _profile.AddViseme();
                EditorUtility.SetDirty(_profile);
            }
        }

        private void DrawAnnotations()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("音频标注", EditorStyles.boldLabel);
            for (int i = 0; i < _profile.Annotations.Count; i++)
            {
                AnimationFacialProfile.AnnotationEntry entry = _profile.Annotations[i];
                EditorGUILayout.BeginHorizontal();
                float time = EditorGUILayout.FloatField(entry.Time);
                var viseme = (Viseme)EditorGUILayout.EnumPopup(entry.Viseme);
                float weight = EditorGUILayout.Slider(entry.Weight, 0f, 1f);
                if (!Mathf.Approximately(time, entry.Time) || viseme != entry.Viseme ||
                    !Mathf.Approximately(weight, entry.Weight))
                {
                    Undo.RecordObject(_profile, "修改音频标注");
                    entry.Time = System.Math.Max(0f, time);
                    entry.Viseme = viseme;
                    entry.Weight = weight;
                    EditorUtility.SetDirty(_profile);
                }

                EditorGUILayout.EndHorizontal();
            }

            if (GUILayout.Button("添加标注"))
            {
                Undo.RecordObject(_profile, "添加标注");
                _profile.AddAnnotation();
                EditorUtility.SetDirty(_profile);
            }

            if (GUILayout.Button("导出 viseme 事件（按时间排序）"))
            {
                var events = _profile.BuildVisemeEvents();
                var builder = new System.Text.StringBuilder();
                builder.AppendLine($"共 {events.Count} 条事件：");
                for (int i = 0; i < events.Count; i++)
                {
                    builder.AppendLine($"{events[i].Time:F3}s  {events[i].Viseme}  w={events[i].Weight:F2}");
                }

                UnityEngine.Debug.Log(builder.ToString());
            }
        }

        private void DrawValidation()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("校验", EditorStyles.boldLabel);
            var issues = _profile.Validate();
            if (issues.Count == 0)
            {
                EditorGUILayout.HelpBox("配置有效。", MessageType.Info);
                return;
            }

            for (int i = 0; i < issues.Count; i++)
            {
                EditorGUILayout.HelpBox(issues[i], MessageType.Warning);
            }
        }
    }
}
