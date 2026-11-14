using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Lod;
using UnityEngine;

namespace HN.Framework.Unity.Level.View.Animation.Lod
{
    /// <summary>
    /// 动画 LOD 中枢（P5）。
    /// </summary>
    /// <remarks>
    /// 按文档 04：屏幕占比 = radius / (distance · tan(fov/2))，多相机取最大；
    /// 档位判定带 ±20% 滞回；结果同时下发给逻辑实例（降采样更新策略）与表现层（骨骼剔除）。
    /// </remarks>
    public sealed class AnimationLodDriver : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("包围球中心，为空时使用当前节点位置。")]
        private Transform _boundsCenter;

        [SerializeField]
        [Tooltip("包围球半径（含缩放）。")]
        private float _boundsRadius = 1f;

        [SerializeField]
        [Tooltip("参与评估的相机，为空时回退到 Camera.main。")]
        private Camera[] _cameras;

        [SerializeField]
        [Range(0f, 0.9f)]
        [Tooltip("滞回比例。")]
        private float _hysteresis = 0.2f;

        private readonly List<Camera> _cameraBuffer = new List<Camera>(4);

        /// <summary>当前档位。</summary>
        public AnimationLodLevel CurrentLevel { get; private set; } = AnimationLodLevel.Full;

        /// <summary>最近一次评估的屏幕占比（调试用）。</summary>
        public double LastScreenPercent { get; private set; }

        /// <summary>包围球中心的世界坐标。</summary>
        public Vector3 BoundsCenter
        {
            get { return _boundsCenter != null ? _boundsCenter.position : transform.position; }
        }

        /// <summary>包围球中心节点（可空，空则使用自身位置）。</summary>
        public Transform BoundsCenterTransform
        {
            get { return _boundsCenter; }
            set { _boundsCenter = value; }
        }

        /// <summary>包围球半径。</summary>
        public float BoundsRadius
        {
            get { return _boundsRadius; }
            set { _boundsRadius = Mathf.Max(0f, value); }
        }

        /// <summary>参与评估的相机集合（为空回退到 <see cref="Camera.main"/>）。</summary>
        public Camera[] Cameras
        {
            get { return _cameras; }
            set { _cameras = value; }
        }

        /// <summary>滞回比例。</summary>
        public float Hysteresis
        {
            get { return _hysteresis; }
            set { _hysteresis = Mathf.Clamp(value, 0f, 0.9f); }
        }

        /// <summary>
        /// 评估并下发 LOD 档位。
        /// </summary>
        /// <param name="instance">逻辑实例（可空）。</param>
        /// <param name="representation">表现层代表（可空）。</param>
        public void TickLod(AnimationLogicInstance instance, AnimationRepresentation representation)
        {
            CollectCameras();

            AnimationVector center = ToAnimationVector(BoundsCenter);
            double radius = Mathf.Max(0f, _boundsRadius);

            double maxPercent = 0d;
            bool visible = false;

            for (int i = 0; i < _cameraBuffer.Count; i++)
            {
                Camera camera = _cameraBuffer[i];
                if (camera == null)
                {
                    continue;
                }

                AnimationLodCamera lodCamera = ToLodCamera(camera);
                double percent = AnimationLodCalculator.ScreenPercentOf(lodCamera, center, radius);
                if (percent > maxPercent)
                {
                    maxPercent = percent;
                }

                if (!visible && AnimationLodCalculator.IsVisible(lodCamera, center, radius))
                {
                    visible = true;
                }
            }

            LastScreenPercent = maxPercent;

            AnimationLodLevel level = AnimationLodCalculator.Evaluate(maxPercent, visible, CurrentLevel, _hysteresis);
            if (level == CurrentLevel)
            {
                return;
            }

            CurrentLevel = level;
            instance?.SetLodLevel(level);
            representation?.SetLod(level);
        }

        private void CollectCameras()
        {
            _cameraBuffer.Clear();

            if (_cameras != null)
            {
                for (int i = 0; i < _cameras.Length; i++)
                {
                    if (_cameras[i] != null)
                    {
                        _cameraBuffer.Add(_cameras[i]);
                    }
                }
            }

            if (_cameraBuffer.Count == 0 && Camera.main != null)
            {
                _cameraBuffer.Add(Camera.main);
            }
        }

        /// <summary>
        /// Unity 相机转逻辑层相机描述。
        /// </summary>
        public static AnimationLodCamera ToLodCamera(Camera camera)
        {
            Transform t = camera.transform;
            AnimationVector position = ToAnimationVector(t.position);
            AnimationVector forward = ToAnimationVector(t.forward).Normalized;

            return camera.orthographic
                ? AnimationLodCamera.Ortho(position, forward, camera.orthographicSize, camera.aspect)
                : AnimationLodCamera.Perspective(position, forward, camera.fieldOfView * Mathf.Deg2Rad, camera.aspect, camera.nearClipPlane, camera.farClipPlane);
        }

        /// <summary>
        /// Vector3 转逻辑层向量。
        /// </summary>
        public static AnimationVector ToAnimationVector(Vector3 value)
        {
            return new AnimationVector(value.x, value.y, value.z);
        }
    }
}
