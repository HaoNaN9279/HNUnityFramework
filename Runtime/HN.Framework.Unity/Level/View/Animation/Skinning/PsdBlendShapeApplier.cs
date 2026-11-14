using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Psd;
using UnityEngine;

namespace HN.Framework.Unity.Level.View.Animation.Skinning
{
    /// <summary>
    /// PSD 路径 A：把校正形状权重写到 <see cref="SkinnedMeshRenderer"/> 的 BlendShape。
    /// </summary>
    /// <remarks>
    /// PSD 配置由 Luban/资产管线注入（文档 05：数据契约在 Core，表现层只消费），不在此序列化。
    /// 驱动关节值取各关节 local rotation 的旋转角（度），由 <see cref="EvaluateFromTransforms"/> 采集；
    /// 需要自定义驱动量（如骨骼距离、FK 链夹角）时改用 <see cref="Evaluate(IReadOnlyList{double})"/>。
    /// 先蒙皮再叠 PSD：本组件只负责 PSD 部分的输出。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class PsdBlendShapeApplier : MonoBehaviour
    {
        [SerializeField]
        private SkinnedMeshRenderer _renderer;

        [SerializeField]
        private Transform[] _driverJoints;

        private readonly List<double> _jointValues = new List<double>(8);
        private double[] _shapeWeights;
        private bool _enabled = true;

        /// <summary>PSD 配置（运行时注入）。</summary>
        public PsdConfig Config { get; set; }

        /// <summary>驱动关节。</summary>
        public Transform[] DriverJoints
        {
            get { return _driverJoints; }
            set { _driverJoints = value; }
        }

        /// <summary>渲染器。</summary>
        public SkinnedMeshRenderer Renderer
        {
            get { return _renderer; }
            set { _renderer = value; }
        }

        /// <summary>最近一次求得的形状权重（只读）。</summary>
        public IReadOnlyList<double> ShapeWeights
        {
            get { return _shapeWeights; }
        }

        /// <summary>
        /// 按 LOD 开关 PSD（文档 05：PSD 每帧求解；Simplified 以下关闭）。
        /// </summary>
        public void SetLod(AnimationLodLevel level)
        {
            _enabled = level <= AnimationLodLevel.Reduced;
            if (!_enabled)
            {
                ClearBlendShapes();
            }
        }

        private void Awake()
        {
            if (_renderer == null)
            {
                _renderer = GetComponent<SkinnedMeshRenderer>();
            }
        }

        /// <summary>是否由外部驱动（由 <see cref="AnimationDeformationDriver"/> 开启，避免重复求解）。</summary>
        public bool ExternallyDriven { get; set; }

        private void LateUpdate()
        {
            if (ExternallyDriven)
            {
                return;
            }

            if (_enabled)
            {
                EvaluateFromTransforms();
            }
        }

        /// <summary>
        /// 执行一次 PSD 求解（P6）：采集关节角 → RBF 权重 → 写 BlendShape。
        /// </summary>
        public void Apply()
        {
            if (_enabled)
            {
                EvaluateFromTransforms();
            }
        }

        /// <summary>
        /// 采集驱动关节旋转角并求值。
        /// </summary>
        public void EvaluateFromTransforms()
        {
            if (_driverJoints == null || _driverJoints.Length == 0)
            {
                return;
            }

            _jointValues.Clear();
            for (int i = 0; i < _driverJoints.Length; i++)
            {
                Transform joint = _driverJoints[i];
                _jointValues.Add(joint != null ? AngleOf(joint.localRotation) : 0d);
            }

            Evaluate(_jointValues);
        }

        /// <summary>
        /// 按给定驱动关节值求值并写入 BlendShape。
        /// </summary>
        public void Evaluate(IReadOnlyList<double> jointValues)
        {
            PsdConfig config = Config;
            if (config == null || _renderer == null || jointValues == null)
            {
                return;
            }

            if (_shapeWeights == null || _shapeWeights.Length != config.CorrectiveShapes.Count)
            {
                _shapeWeights = new double[config.CorrectiveShapes.Count];
            }

            PsdEvaluator.ComputeShapeWeights(config, jointValues, _shapeWeights);

            for (int i = 0; i < _shapeWeights.Length; i++)
            {
                CorrectiveShape shape = config.CorrectiveShapes[i];
                if (shape.BlendShapeIndex < 0)
                {
                    continue;
                }

                _renderer.SetBlendShapeWeight(shape.BlendShapeIndex, (float)(_shapeWeights[i] * 100d));
            }
        }

        /// <summary>
        /// 清空所有校正形状权重。
        /// </summary>
        public void ClearBlendShapes()
        {
            PsdConfig config = Config;
            if (_renderer == null || config == null || _shapeWeights == null)
            {
                return;
            }

            for (int i = 0; i < _shapeWeights.Length && i < config.CorrectiveShapes.Count; i++)
            {
                int index = config.CorrectiveShapes[i].BlendShapeIndex;
                if (index >= 0)
                {
                    _renderer.SetBlendShapeWeight(index, 0f);
                }
            }
        }

        private static double AngleOf(Quaternion rotation)
        {
            // 2·acos(|w|) 为旋转角，转成角度制
            double w = Mathf.Abs(rotation.w);
            return 2d * System.Math.Acos(w > 1d ? 1d : w) * Mathf.Rad2Deg;
        }
    }
}
