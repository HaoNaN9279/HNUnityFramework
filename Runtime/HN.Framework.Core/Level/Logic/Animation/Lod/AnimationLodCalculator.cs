using System;

namespace HN.Framework.Core.Level.Logic.Animation.Lod
{
    /// <summary>
    /// 动画 LOD 使用的轻量相机描述（由表现层从 Unity Camera 转换，逻辑层不依赖 UnityEngine）。
    /// </summary>
    public struct AnimationLodCamera
    {
        /// <summary>相机世界位置。</summary>
        public AnimationVector Position;

        /// <summary>相机前向（单位向量）。</summary>
        public AnimationVector Forward;

        /// <summary>相机上向（单位向量）。</summary>
        public AnimationVector Up;

        /// <summary>垂直视场角（弧度）。透视相机有效。</summary>
        public double FieldOfView;

        /// <summary>是否正交。</summary>
        public bool Orthographic;

        /// <summary>正交尺寸（半高）。</summary>
        public double OrthographicSize;

        /// <summary>宽高比。</summary>
        public double Aspect;

        /// <summary>近裁剪面。</summary>
        public double NearClip;

        /// <summary>远裁剪面。</summary>
        public double FarClip;

        /// <summary>
        /// 构造透视相机。
        /// </summary>
        public static AnimationLodCamera Perspective(AnimationVector position, AnimationVector forward, double fieldOfViewRadians, double aspect, double nearClip = 0.1d, double farClip = 1000d)
        {
            return new AnimationLodCamera
            {
                Position = position,
                Forward = forward.Normalized,
                Up = AnimationVector.Up,
                FieldOfView = fieldOfViewRadians,
                Orthographic = false,
                OrthographicSize = 1d,
                Aspect = aspect <= 0d ? 1d : aspect,
                NearClip = nearClip,
                FarClip = farClip,
            };
        }

        /// <summary>
        /// 构造正交相机。
        /// </summary>
        public static AnimationLodCamera Ortho(AnimationVector position, AnimationVector forward, double orthographicSize, double aspect)
        {
            return new AnimationLodCamera
            {
                Position = position,
                Forward = forward.Normalized,
                Up = AnimationVector.Up,
                FieldOfView = 0d,
                Orthographic = true,
                OrthographicSize = orthographicSize <= 0d ? 1d : orthographicSize,
                Aspect = aspect <= 0d ? 1d : aspect,
                NearClip = 0.1d,
                FarClip = 1000d,
            };
        }
    }

    /// <summary>
    /// 动画 LOD 计算：屏幕占比、视锥剔除、带滞回的档位判定、更新策略映射。
    /// </summary>
    public static class AnimationLodCalculator
    {
        /// <summary>L0 下限（屏幕占比 &gt; 该值为 L0）。</summary>
        public const double Level0Threshold = 0.15d;

        /// <summary>L1 区间上限（0.05 ~ 0.15）。</summary>
        public const double Level1Threshold = 0.05d;

        /// <summary>L2 区间下限（0.01 ~ 0.05）。</summary>
        public const double Level2Threshold = 0.01d;

        /// <summary>默认滞回比例（±20%）。</summary>
        public const double DefaultHysteresis = 0.2d;

        /// <summary>
        /// 屏幕占比（透视）：<c>radius / (distance · tan(fov/2))</c>。
        /// </summary>
        public static double ScreenPercent(double boundingRadius, double distance, double fieldOfViewRadians)
        {
            if (boundingRadius <= 0d)
            {
                return 0d;
            }

            double tanHalf = Math.Tan(fieldOfViewRadians * 0.5d);
            double denominator = Math.Max(distance, 1e-4d) * Math.Max(tanHalf, 1e-4d);
            return boundingRadius / denominator;
        }

        /// <summary>
        /// 屏幕占比（正交）：<c>radius / orthographicSize</c>。
        /// </summary>
        public static double ScreenPercentOrthographic(double boundingRadius, double orthographicSize)
        {
            if (boundingRadius <= 0d)
            {
                return 0d;
            }

            return boundingRadius / Math.Max(orthographicSize, 1e-4d);
        }

        /// <summary>
        /// 相机到点的距离。
        /// </summary>
        public static double DistanceTo(in AnimationLodCamera camera, AnimationVector position)
        {
            return (position - camera.Position).Magnitude;
        }

        /// <summary>
        /// 计算屏幕占比（自动区分正交/透视）。
        /// </summary>
        public static double ScreenPercentOf(in AnimationLodCamera camera, AnimationVector position, double boundingRadius)
        {
            double distance = DistanceTo(camera, position);
            if (camera.Orthographic)
            {
                return ScreenPercentOrthographic(boundingRadius, camera.OrthographicSize);
            }

            return ScreenPercent(boundingRadius, distance, camera.FieldOfView);
        }

        /// <summary>
        /// 包围球视锥测试。
        /// </summary>
        /// <returns>完全或部分可见返回 <c>true</c>。</returns>
        public static bool IsVisible(in AnimationLodCamera camera, AnimationVector position, double boundingRadius)
        {
            AnimationVector toPoint = position - camera.Position;
            double forwardDistance = AnimationVector.Dot(toPoint, camera.Forward);
            double radius = Math.Max(boundingRadius, 0d);

            if (forwardDistance + radius < camera.NearClip)
            {
                return false;
            }

            if (forwardDistance - radius > camera.FarClip)
            {
                return false;
            }

            if (camera.Orthographic)
            {
                double halfWidth = camera.OrthographicSize * camera.Aspect;
                AnimationVector right = AnimationVector.Cross(camera.Up, camera.Forward).Normalized;
                double side = Math.Abs(AnimationVector.Dot(toPoint, right));
                double vertical = Math.Abs(AnimationVector.Dot(toPoint, camera.Up));
                return side - radius <= halfWidth && vertical - radius <= camera.OrthographicSize;
            }

            double tanHalf = Math.Tan(camera.FieldOfView * 0.5d);
            double halfHeight = Math.Max(forwardDistance, 0d) * tanHalf;
            double halfWidthP = halfHeight * camera.Aspect;

            AnimationVector rightP = AnimationVector.Cross(camera.Up, camera.Forward).Normalized;
            double sideP = Math.Abs(AnimationVector.Dot(toPoint, rightP));
            double verticalP = Math.Abs(AnimationVector.Dot(toPoint, camera.Up));
            return sideP - radius <= halfWidthP && verticalP - radius <= halfHeight;
        }

        /// <summary>
        /// 带滞回的档位判定。
        /// </summary>
        /// <param name="screenPercent">屏幕占比。</param>
        /// <param name="visible">是否在视锥内。</param>
        /// <param name="current">当前档位。</param>
        /// <param name="hysteresis">滞回比例（0~1）。</param>
        public static AnimationLodLevel Evaluate(double screenPercent, bool visible, AnimationLodLevel current, double hysteresis = DefaultHysteresis)
        {
            if (!visible)
            {
                return AnimationLodLevel.Culled;
            }

            AnimationLodLevel target = Classify(screenPercent);

            if (target == current)
            {
                return current;
            }

            // 剔除档没有「下界」可加滞回，占比跌破简化档下界即直接剔除
            if (target == AnimationLodLevel.Culled)
            {
                return AnimationLodLevel.Culled;
            }

            // 降档需要低于区间下限，避免边缘抖动；升档需要高于区间上限
            bool downgrade = target > current;
            double boundary = GetBoundary(target, downgrade);
            double margin = Math.Max(Math.Min(hysteresis, 0.9d), 0d) * boundary;

            if (downgrade)
            {
                return screenPercent < boundary - margin ? target : current;
            }

            return screenPercent > boundary + margin ? target : current;
        }

        /// <summary>
        /// 按屏幕占比分级（不含滞回）。
        /// </summary>
        public static AnimationLodLevel Classify(double screenPercent)
        {
            if (screenPercent > Level0Threshold)
            {
                return AnimationLodLevel.Full;
            }

            if (screenPercent > Level1Threshold)
            {
                return AnimationLodLevel.Reduced;
            }

            if (screenPercent > Level2Threshold)
            {
                return AnimationLodLevel.Simplified;
            }

            return AnimationLodLevel.Culled;
        }

        private static double GetBoundary(AnimationLodLevel level, bool downgrade)
        {
            switch (level)
            {
                case AnimationLodLevel.Full:
                    return Level0Threshold;
                case AnimationLodLevel.Reduced:
                    return Level1Threshold;
                case AnimationLodLevel.Simplified:
                    return Level2Threshold;
                default:
                    return downgrade ? 0d : Level2Threshold;
            }
        }

        /// <summary>
        /// 档位对应的更新策略。
        /// </summary>
        public static AnimationUpdatePolicy GetUpdatePolicy(AnimationLodLevel level)
        {
            switch (level)
            {
                case AnimationLodLevel.Full:
                    return AnimationUpdatePolicy.EveryFrame;
                case AnimationLodLevel.Reduced:
                    return AnimationUpdatePolicy.Throttled;
                case AnimationLodLevel.Simplified:
                    return AnimationUpdatePolicy.EventDriven;
                default:
                    return AnimationUpdatePolicy.Paused;
            }
        }

        /// <summary>
        /// 档位对应的相位推进倍率（降采样时用于保持相位速度）。
        /// </summary>
        public static double GetPhaseUpdateMultiplier(AnimationLodLevel level)
        {
            return level == AnimationLodLevel.Reduced ? 2d : 1d;
        }
    }
}
