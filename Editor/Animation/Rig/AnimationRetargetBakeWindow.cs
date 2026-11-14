using System;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using UnityEditor;
using UnityEngine;

namespace HN.Framework.Editor.Animation.Rig
{
    /// <summary>
    /// 静态重定向烘焙窗口（文档 17 八-2）：源 clip + 骨骼路径映射 → 目标骨架 clip。
    /// </summary>
    public sealed class AnimationRetargetBakeWindow : EditorWindow
    {
        private AnimationClip _sourceClip;
        private string _sourcePaths = "Root/Hips\nRoot/Hips/Spine";
        private string _targetPaths = "Armature/Hips\nArmature/Hips/Spine";
        private float _sampleRate = 30f;
        private bool _bakePosition;
        private string _outputPath = "Assets/Retargeted.anim";
        private string _report = string.Empty;

        [MenuItem("HN/Framework/Animation/重定向烘焙")]
        public static void Open()
        {
            var window = GetWindow<AnimationRetargetBakeWindow>("重定向烘焙");
            window.minSize = new Vector2(520f, 300f);
        }

        private void OnGUI()
        {
            _sourceClip = (AnimationClip)EditorGUILayout.ObjectField("源片段", _sourceClip, typeof(AnimationClip), false);
            _sampleRate = Mathf.Max(1f, EditorGUILayout.FloatField("采样帧率", _sampleRate));
            _bakePosition = EditorGUILayout.Toggle("烘焙位置通道", _bakePosition);

            EditorGUILayout.LabelField("骨骼路径（每行一个，源与目标数量需一致）", EditorStyles.boldLabel);
            _sourcePaths = EditorGUILayout.TextArea(_sourcePaths, GUILayout.Height(72f));
            _targetPaths = EditorGUILayout.TextArea(_targetPaths, GUILayout.Height(72f));
            _outputPath = EditorGUILayout.TextField("输出路径", _outputPath);

            if (GUILayout.Button("烘焙"))
            {
                Bake();
            }

            if (!string.IsNullOrEmpty(_report))
            {
                EditorGUILayout.HelpBox(_report, MessageType.Info);
            }
        }

        private void Bake()
        {
            string[] sourcePaths = SplitPaths(_sourcePaths);
            string[] targetPaths = SplitPaths(_targetPaths);
            if (sourcePaths.Length != targetPaths.Length)
            {
                _report = "源与目标路径数量不一致。";
                return;
            }

            int count = sourcePaths.Length;
            var identity = new AnimationQuaternion[count];
            for (int i = 0; i < count; i++)
            {
                identity[i] = AnimationQuaternion.Identity;
            }

            AnimationClip baked = AnimationRetargetBakeUtility.Bake(new RetargetBakeRequest
            {
                SourceClip = _sourceClip,
                SourceBonePaths = sourcePaths,
                TargetBonePaths = targetPaths,
                SourcePose = identity,
                TargetPose = identity,
                SampleRate = _sampleRate,
                BakePosition = _bakePosition,
                AssetPath = string.IsNullOrEmpty(_outputPath) ? null : _outputPath,
            });

            _report = baked == null
                ? "烘焙失败：请检查源片段与路径。"
                : $"已烘焙 {count} 根骨骼，长度 {baked.length:F2}s，" +
                  $"曲线 {AnimationUtility.GetCurveBindings(baked).Length} 条。";
        }

        private static string[] SplitPaths(string text)
        {
            string[] raw = (text ?? string.Empty).Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            int count = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(raw[i]))
                {
                    count++;
                }
            }

            var result = new string[count];
            int cursor = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(raw[i]))
                {
                    result[cursor++] = raw[i].Trim();
                }
            }

            return result;
        }
    }
}
