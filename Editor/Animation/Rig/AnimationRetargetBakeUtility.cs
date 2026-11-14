using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.Rig;
using UnityEditor;
using UnityEngine;

namespace HN.Framework.Editor.Animation.Rig
{
    /// <summary>
    /// 静态烘焙参数（文档 17：静态烘焙为主）：把源 clip 的局部旋转按对位姿态差量转换到目标骨骼路径。
    /// </summary>
    public sealed class RetargetBakeRequest
    {
        /// <summary>源动画片段。</summary>
        public AnimationClip SourceClip;

        /// <summary>源骨骼路径（与 <see cref="TargetBonePaths"/> 一一对应）。</summary>
        public string[] SourceBonePaths;

        /// <summary>目标骨骼路径。</summary>
        public string[] TargetBonePaths;

        /// <summary>源对位姿态（每元素对应一根骨骼）。</summary>
        public AnimationQuaternion[] SourcePose;

        /// <summary>目标对位姿态（每元素对应一根骨骼）。</summary>
        public AnimationQuaternion[] TargetPose;

        /// <summary>采样帧率。</summary>
        public float SampleRate = 30f;

        /// <summary>是否同时烘焙位置通道。</summary>
        public bool BakePosition;

        /// <summary>输出资产路径；为空时只返回内存片段。</summary>
        public string AssetPath;
    }

    /// <summary>
    /// 静态重定向烘焙（文档 17 八-2）：采样源曲线 → 按对位姿态差量转换 → 写入目标骨架的 clip。
    /// </summary>
    public static class AnimationRetargetBakeUtility
    {
        /// <summary>
        /// 执行烘焙。
        /// </summary>
        /// <param name="request">烘焙参数。</param>
        /// <returns>生成的目标 clip；参数非法时返回 null。</returns>
        public static AnimationClip Bake(RetargetBakeRequest request)
        {
            if (request == null || request.SourceClip == null || request.SourceBonePaths == null ||
                request.TargetBonePaths == null || request.SourcePose == null || request.TargetPose == null)
            {
                return null;
            }

            if (request.SourceBonePaths.Length != request.TargetBonePaths.Length)
            {
                return null;
            }

            float length = request.SourceClip.length;
            if (length <= 0f)
            {
                return null;
            }

            float rate = Mathf.Max(1f, request.SampleRate);
            int sampleCount = Mathf.Max(2, Mathf.CeilToInt(length * rate) + 1);
            var baked = new AnimationClip { name = request.SourceClip.name + "_retarget", frameRate = rate };
            int boneCount = request.SourceBonePaths.Length;

            for (int bone = 0; bone < boneCount; bone++)
            {
                string sourcePath = request.SourceBonePaths[bone];
                string targetPath = request.TargetBonePaths[bone];
                if (string.IsNullOrEmpty(sourcePath) || string.IsNullOrEmpty(targetPath))
                {
                    continue;
                }

                AnimationQuaternion sourceReference = GetPose(request.SourcePose, bone);
                AnimationQuaternion targetReference = GetPose(request.TargetPose, bone);

                var xCurve = new AnimationCurve();
                var yCurve = new AnimationCurve();
                var zCurve = new AnimationCurve();
                var wCurve = new AnimationCurve();

                for (int sample = 0; sample < sampleCount; sample++)
                {
                    float time = Mathf.Min(length, sample / rate);
                    Quaternion sourceRotation = SampleRotation(request.SourceClip, sourcePath, time) ??
                                                Quaternion.identity;

                    AnimationQuaternion source = new AnimationQuaternion(sourceRotation.x, sourceRotation.y,
                        sourceRotation.z, sourceRotation.w);
                    AnimationQuaternion delta = AnimationQuaternion.Multiply(sourceReference.Conjugate.Normalized,
                        source.Normalized);
                    AnimationQuaternion result = AnimationQuaternion.Multiply(targetReference, delta).Normalized;

                    xCurve.AddKey(time, (float)result.X);
                    yCurve.AddKey(time, (float)result.Y);
                    zCurve.AddKey(time, (float)result.Z);
                    wCurve.AddKey(time, (float)result.W);
                }

                AnimationUtility.SetEditorCurve(baked,
                    EditorCurveBinding.FloatCurve(targetPath, typeof(Transform), "m_LocalRotation.x"), xCurve);
                AnimationUtility.SetEditorCurve(baked,
                    EditorCurveBinding.FloatCurve(targetPath, typeof(Transform), "m_LocalRotation.y"), yCurve);
                AnimationUtility.SetEditorCurve(baked,
                    EditorCurveBinding.FloatCurve(targetPath, typeof(Transform), "m_LocalRotation.z"), zCurve);
                AnimationUtility.SetEditorCurve(baked,
                    EditorCurveBinding.FloatCurve(targetPath, typeof(Transform), "m_LocalRotation.w"), wCurve);

                if (request.BakePosition)
                {
                    BakePositionChannel(baked, request.SourceClip, sourcePath, targetPath, length, rate, sampleCount);
                }
            }

            if (!string.IsNullOrEmpty(request.AssetPath))
            {
                AssetDatabase.CreateAsset(baked, request.AssetPath);
                AssetDatabase.SaveAssets();
            }

            return baked;
        }

        private static void BakePositionChannel(AnimationClip baked, AnimationClip source, string sourcePath,
            string targetPath, float length, float rate, int sampleCount)
        {
            var xCurve = new AnimationCurve();
            var yCurve = new AnimationCurve();
            var zCurve = new AnimationCurve();
            for (int sample = 0; sample < sampleCount; sample++)
            {
                float time = Mathf.Min(length, sample / rate);
                Vector3 position = SamplePosition(source, sourcePath, time);
                xCurve.AddKey(time, position.x);
                yCurve.AddKey(time, position.y);
                zCurve.AddKey(time, position.z);
            }

            AnimationUtility.SetEditorCurve(baked,
                EditorCurveBinding.FloatCurve(targetPath, typeof(Transform), "m_LocalPosition.x"), xCurve);
            AnimationUtility.SetEditorCurve(baked,
                EditorCurveBinding.FloatCurve(targetPath, typeof(Transform), "m_LocalPosition.y"), yCurve);
            AnimationUtility.SetEditorCurve(baked,
                EditorCurveBinding.FloatCurve(targetPath, typeof(Transform), "m_LocalPosition.z"), zCurve);
        }

        private static AnimationQuaternion GetPose(AnimationQuaternion[] pose, int index)
        {
            return index >= 0 && index < pose.Length ? pose[index] : AnimationQuaternion.Identity;
        }

        private static Quaternion? SampleRotation(AnimationClip clip, string path, float time)
        {
            bool hasX = TryGetCurve(clip, path, "m_LocalRotation.x", out AnimationCurve x);
            bool hasY = TryGetCurve(clip, path, "m_LocalRotation.y", out AnimationCurve y);
            bool hasZ = TryGetCurve(clip, path, "m_LocalRotation.z", out AnimationCurve z);
            bool hasW = TryGetCurve(clip, path, "m_LocalRotation.w", out AnimationCurve w);
            if (!hasX && !hasY && !hasZ && !hasW)
            {
                return null;
            }

            return new Quaternion(hasX ? x.Evaluate(time) : 0f, hasY ? y.Evaluate(time) : 0f,
                hasZ ? z.Evaluate(time) : 0f, hasW ? w.Evaluate(time) : 1f);
        }

        private static Vector3 SamplePosition(AnimationClip clip, string path, float time)
        {
            float x = TryGetCurve(clip, path, "m_LocalPosition.x", out AnimationCurve cx) ? cx.Evaluate(time) : 0f;
            float y = TryGetCurve(clip, path, "m_LocalPosition.y", out AnimationCurve cy) ? cy.Evaluate(time) : 0f;
            float z = TryGetCurve(clip, path, "m_LocalPosition.z", out AnimationCurve cz) ? cz.Evaluate(time) : 0f;
            return new Vector3(x, y, z);
        }

        private static bool TryGetCurve(AnimationClip clip, string path, string property, out AnimationCurve curve)
        {
            curve = AnimationUtility.GetEditorCurve(clip,
                EditorCurveBinding.FloatCurve(path, typeof(Transform), property));
            if (curve != null && curve.length > 0)
            {
                return true;
            }

            // 兼容两种命名：Unity 内部存 m_LocalRotation.*，早期代码与部分工具用 localRotation.*
            string alternative = property.StartsWith("m_Local", StringComparison.Ordinal)
                ? property.Substring(2)
                : "m_" + char.ToUpperInvariant(property[0]) + property.Substring(1);
            curve = AnimationUtility.GetEditorCurve(clip,
                EditorCurveBinding.FloatCurve(path, typeof(Transform), alternative));
            return curve != null && curve.length > 0;
        }
    }
}
