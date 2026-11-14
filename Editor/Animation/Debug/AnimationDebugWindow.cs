using System.Text;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Unity.Driver.Platform;
using UnityEditor;
using UnityEngine;

namespace HN.Framework.Editor.Animation.Debug
{
    /// <summary>
    /// 动画运行时调试器：只读展示场景内每个 <see cref="AnimationLogicSystem"/> 实例的状态、
    /// 层权重、Montage 与 LOD 档位。
    /// </summary>
    public sealed class AnimationDebugWindow : EditorWindow
    {
        private Vector2 _scroll;
        private float _nextRepaint;
        private bool _autoRefresh = true;

        [MenuItem("HN/Framework/Animation/动画调试器")]
        public static void Open()
        {
            var window = GetWindow<AnimationDebugWindow>("动画调试器");
            window.minSize = new Vector2(360f, 220f);
        }

        private void OnEnable()
        {
            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
        }

        private void OnEditorUpdate()
        {
            if (!_autoRefresh || !Application.isPlaying)
            {
                return;
            }

            if (Time.realtimeSinceStartup < _nextRepaint)
            {
                return;
            }

            _nextRepaint = Time.realtimeSinceStartup + 0.2f;
            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            _autoRefresh = GUILayout.Toggle(_autoRefresh, "自动刷新", EditorStyles.toolbarButton, GUILayout.Width(70f));
            if (GUILayout.Button("立即刷新", EditorStyles.toolbarButton, GUILayout.Width(70f)))
            {
                Repaint();
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label(Application.isPlaying ? "Play Mode" : "Edit Mode（仅静态信息）",
                EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            string text = BuildReport();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.TextArea(text, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private static string BuildReport()
        {
            GameWorldDriver[] drivers = Object.FindObjectsByType<GameWorldDriver>(FindObjectsSortMode.None);
            if (drivers == null || drivers.Length == 0)
            {
                return "场景中没有 GameWorldDriver。";
            }

            var builder = new StringBuilder();
            for (int i = 0; i < drivers.Length; i++)
            {
                GameWorldDriver driver = drivers[i];
                if (driver == null || driver.World == null)
                {
                    continue;
                }

                AnimationLogicSystem system = driver.World.AnimationLogicSystem;
                builder.Append("World: ").Append(driver.gameObject.name)
                    .Append("   实例数: ").Append(system != null ? system.Count : 0).Append('\n');

                if (system == null)
                {
                    continue;
                }

                for (int j = 0; j < system.Count; j++)
                {
                    builder.Append('\n').Append(AnimationDebugFormatter.Describe(system.Instances[j]));
                }
            }

            return builder.ToString();
        }
    }
}
