using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using UnityEditor;
using UnityEngine;

namespace HN.Framework.Editor.Animation.Timeline
{
    /// <summary>
    /// 动画时间轴标注工具：在一份 <see cref="AnimationTimelineAnnotationAsset"/> 上标注
    /// sync marker、montage 通知与 motion warping 窗口，并实时校验（文档 13/14/15 的 Editor 部分）。
    /// </summary>
    public sealed class AnimationTimelineAnnotationWindow : EditorWindow
    {
        private const float TimelineHeight = 64f;

        private AnimationTimelineAnnotationAsset _asset;
        private Vector2 _scroll;

        private string _markerName = "marker";
        private float _markerTime = 0.5f;
        private AnimationSyncSemantic _markerSemantic = AnimationSyncSemantic.FootPlantLeft;

        private string _notifyName = "notify";
        private float _notifyTime = 0.5f;
        private string _notifyPayload = string.Empty;
        private bool _notifyOnce = true;

        private float _warpStart = 0.2f;
        private float _warpEnd = 0.8f;
        private AnimationWarpType _warpType = AnimationWarpType.Combined;

        [MenuItem("HN/Framework/Animation/时间轴标注")]
        public static void Open()
        {
            var window = GetWindow<AnimationTimelineAnnotationWindow>("时间轴标注");
            window.minSize = new Vector2(460f, 320f);
        }

        private void OnSelectionChange()
        {
            if (Selection.activeObject is AnimationTimelineAnnotationAsset asset)
            {
                _asset = asset;
                Repaint();
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            _asset = (AnimationTimelineAnnotationAsset)EditorGUILayout.ObjectField(_asset,
                typeof(AnimationTimelineAnnotationAsset), false, GUILayout.Width(280f));

            if (GUILayout.Button("新建标注资产", EditorStyles.toolbarButton, GUILayout.Width(100f)))
            {
                CreateAsset();
            }

            EditorGUILayout.EndHorizontal();

            if (_asset == null)
            {
                EditorGUILayout.HelpBox("选择或新建一个时间轴标注资产。", MessageType.Info);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawHeader();
            DrawTimeline();
            DrawMarkers();
            DrawNotifies();
            DrawWarpWindows();
            DrawValidation();
            EditorGUILayout.EndScrollView();
        }

        private void DrawHeader()
        {
            EditorGUI.BeginChangeCheck();
            string stateName = EditorGUILayout.TextField("状态名", _asset.StateName);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_asset, "修改动画状态名");
                _asset.StateName = stateName;
                EditorUtility.SetDirty(_asset);
            }

            EditorGUILayout.LabelField("同步标记 / 通知 / 窗口均以归一化时间 [0,1] 标注。", EditorStyles.miniLabel);
        }

        private void DrawTimeline()
        {
            Rect rect = GUILayoutUtility.GetRect(10f, TimelineHeight, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, new Color(0.18f, 0.18f, 0.18f));

            Handles.BeginGUI();
            Handles.color = new Color(0.4f, 0.4f, 0.4f);
            for (int i = 0; i <= 10; i++)
            {
                float x = Mathf.Lerp(rect.x, rect.xMax, i / 10f);
                Handles.DrawLine(new Vector3(x, rect.y), new Vector3(x, rect.yMax));
            }

            IReadOnlyList<AnimationTimelineAnnotationAsset.WarpWindowEntry> windows = _asset.WarpWindows;
            for (int i = 0; i < windows.Count; i++)
            {
                var band = new Rect(
                    Mathf.Lerp(rect.x, rect.xMax, windows[i].StartNormalizedTime),
                    rect.y + 4f,
                    Mathf.Max(2f, Mathf.Lerp(rect.x, rect.xMax, windows[i].EndNormalizedTime) -
                                   Mathf.Lerp(rect.x, rect.xMax, windows[i].StartNormalizedTime)),
                    rect.height * 0.35f);
                EditorGUI.DrawRect(band, new Color(0.25f, 0.5f, 0.9f, 0.6f));
            }

            Handles.color = Color.green;
            IReadOnlyList<AnimationTimelineAnnotationAsset.MarkerEntry> markers = _asset.Markers;
            for (int i = 0; i < markers.Count; i++)
            {
                float x = Mathf.Lerp(rect.x, rect.xMax, markers[i].NormalizedTime);
                Handles.DrawLine(new Vector3(x, rect.y + rect.height * 0.42f), new Vector3(x, rect.yMax));
            }

            Handles.color = new Color(1f, 0.8f, 0.2f);
            IReadOnlyList<AnimationTimelineAnnotationAsset.NotifyEntry> notifies = _asset.Notifies;
            for (int i = 0; i < notifies.Count; i++)
            {
                float x = Mathf.Lerp(rect.x, rect.xMax, notifies[i].NormalizedTime);
                Handles.DrawLine(new Vector3(x, rect.y + rect.height * 0.62f), new Vector3(x, rect.yMax));
            }

            Handles.EndGUI();
        }

        private void DrawMarkers()
        {
            EditorGUILayout.LabelField("同步标记（sync marker）", EditorStyles.boldLabel);
            IReadOnlyList<AnimationTimelineAnnotationAsset.MarkerEntry> markers = _asset.Markers;
            for (int i = 0; i < markers.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"{markers[i].Name}  @{markers[i].NormalizedTime:F3}  {markers[i].Semantic}");
                if (GUILayout.Button("删除", GUILayout.Width(48f)))
                {
                    Undo.RecordObject(_asset, "删除 sync marker");
                    _asset.RemoveMarker(i);
                    EditorUtility.SetDirty(_asset);
                    break;
                }

                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.BeginHorizontal();
            _markerName = EditorGUILayout.TextField(_markerName, GUILayout.Width(100f));
            _markerTime = EditorGUILayout.Slider(_markerTime, 0f, 1f);
            _markerSemantic = (AnimationSyncSemantic)EditorGUILayout.EnumPopup(_markerSemantic);
            if (GUILayout.Button("添加", GUILayout.Width(48f)))
            {
                Undo.RecordObject(_asset, "添加 sync marker");
                _asset.AddMarker(_markerName, _markerTime, _markerSemantic);
                EditorUtility.SetDirty(_asset);
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawNotifies()
        {
            EditorGUILayout.LabelField("Montage 通知", EditorStyles.boldLabel);
            IReadOnlyList<AnimationTimelineAnnotationAsset.NotifyEntry> notifies = _asset.Notifies;
            for (int i = 0; i < notifies.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(
                    $"{notifies[i].EventName}  @{notifies[i].NormalizedTime:F3}  once={notifies[i].OncePerPlay}  payload={notifies[i].Payload}");
                if (GUILayout.Button("删除", GUILayout.Width(48f)))
                {
                    Undo.RecordObject(_asset, "删除 montage 通知");
                    _asset.RemoveNotify(i);
                    EditorUtility.SetDirty(_asset);
                    break;
                }

                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.BeginHorizontal();
            _notifyName = EditorGUILayout.TextField(_notifyName, GUILayout.Width(100f));
            _notifyPayload = EditorGUILayout.TextField(_notifyPayload, GUILayout.Width(100f));
            _notifyTime = EditorGUILayout.Slider(_notifyTime, 0f, 1f);
            _notifyOnce = EditorGUILayout.ToggleLeft("仅一次", _notifyOnce, GUILayout.Width(60f));
            if (GUILayout.Button("添加", GUILayout.Width(48f)))
            {
                Undo.RecordObject(_asset, "添加 montage 通知");
                _asset.AddNotify(_notifyName, _notifyTime, _notifyPayload, _notifyOnce);
                EditorUtility.SetDirty(_asset);
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawWarpWindows()
        {
            EditorGUILayout.LabelField("Motion Warping 窗口", EditorStyles.boldLabel);
            IReadOnlyList<AnimationTimelineAnnotationAsset.WarpWindowEntry> windows = _asset.WarpWindows;
            for (int i = 0; i < windows.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(
                    $"[{windows[i].StartNormalizedTime:F3}, {windows[i].EndNormalizedTime:F3}]  {windows[i].Type}");
                if (GUILayout.Button("删除", GUILayout.Width(48f)))
                {
                    Undo.RecordObject(_asset, "删除 warp 窗口");
                    _asset.RemoveWarpWindow(i);
                    EditorUtility.SetDirty(_asset);
                    break;
                }

                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.BeginHorizontal();
            _warpStart = EditorGUILayout.Slider(_warpStart, 0f, 1f);
            _warpEnd = EditorGUILayout.Slider(_warpEnd, 0f, 1f);
            _warpType = (AnimationWarpType)EditorGUILayout.EnumPopup(_warpType);
            if (GUILayout.Button("添加", GUILayout.Width(48f)))
            {
                Undo.RecordObject(_asset, "添加 warp 窗口");
                _asset.AddWarpWindow(_warpStart, _warpEnd, _warpType);
                EditorUtility.SetDirty(_asset);
            }

            EditorGUILayout.EndHorizontal();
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

        private static void CreateAsset()
        {
            string path = EditorUtility.SaveFilePanelInProject("新建时间轴标注", "AnimationTimeline", "asset",
                "选择保存位置");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var asset = CreateInstance<AnimationTimelineAnnotationAsset>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            Selection.activeObject = asset;
        }
    }
}
