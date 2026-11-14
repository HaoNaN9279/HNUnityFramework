using HN.Framework.Core.Level.Logic.Animation;
using UnityEngine;

namespace HN.Framework.Unity.Level.View.Animation.Skinning
{
    /// <summary>
    /// 表现层形变链编排（文档 05：P7 蒙皮 → P6 PSD 叠加，全程 LOD 受控）。
    /// </summary>
    /// <remarks>
    /// 单独挂载时 <see cref="PsdBlendShapeApplier"/> / <see cref="DualQuaternionMeshSkinner"/> 各自在
    /// <c>LateUpdate</c> 执行，执行顺序由 Unity 决定；本组件把两者收编到自己的一次 <c>LateUpdate</c> 中，
    /// 固定为「先蒙皮、后叠 PSD 校正」，并按 LOD 档位跳过不需要的步骤。
    /// 若挂了 <see cref="AnimationGpuDeformationSkinner"/> 且已烘焙成功，则蒙皮优先走 GPU 路径。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class AnimationDeformationDriver : MonoBehaviour
    {
        [SerializeField] private PsdBlendShapeApplier _psd;
        [SerializeField] private DualQuaternionMeshSkinner _skinner;
        [SerializeField] private AnimationGpuDeformationSkinner _gpuSkinner;

        [Tooltip("L2 及以下是否仍需 DQ 蒙皮（关闭则由引擎默认 LBS 负责）")]
        [SerializeField] private bool _skinBelowL2 = true;

        private AnimationLodLevel _level = AnimationLodLevel.Full;

        /// <summary>PSD 求解器。</summary>
        public PsdBlendShapeApplier Psd => _psd;

        /// <summary>CPU 蒙皮器。</summary>
        public DualQuaternionMeshSkinner Skinner => _skinner;

        /// <summary>GPU 蒙皮器（可为空）。</summary>
        public AnimationGpuDeformationSkinner GpuSkinner => _gpuSkinner;

        /// <summary>当前 LOD 档位。</summary>
        public AnimationLodLevel Level => _level;

        /// <summary>
        /// 绑定子组件（同时把它们标记为外部驱动）。
        /// </summary>
        public void Bind(PsdBlendShapeApplier psd, DualQuaternionMeshSkinner skinner)
        {
            Bind(psd, skinner, _gpuSkinner);
        }

        /// <summary>
        /// 绑定子组件（含 GPU 蒙皮器），并把被接管的组件标记为外部驱动。
        /// </summary>
        /// <param name="psd">PSD 求解器。</param>
        /// <param name="skinner">CPU 蒙皮器。</param>
        /// <param name="gpuSkinner">GPU 蒙皮器，可为空。</param>
        public void Bind(PsdBlendShapeApplier psd, DualQuaternionMeshSkinner skinner, AnimationGpuDeformationSkinner gpuSkinner)
        {
            _psd = psd;
            _skinner = skinner;
            _gpuSkinner = gpuSkinner;

            if (_psd != null)
            {
                _psd.ExternallyDriven = true;
            }

            if (_skinner != null)
            {
                _skinner.ExternallyDriven = true;
            }
        }

        /// <summary>按 LOD 档位裁剪形变步骤。</summary>
        public void SetLod(AnimationLodLevel level)
        {
            _level = level;
            if (_psd != null)
            {
                _psd.SetLod(level);
            }

            if (_gpuSkinner != null)
            {
                _gpuSkinner.SetLod(level);
            }
        }

        /// <summary>
        /// 执行一次形变：先 P7 蒙皮、再 P6 PSD 叠加。
        /// </summary>
        public void Apply()
        {
            if (_level == AnimationLodLevel.Culled)
            {
                return;
            }

            bool skinAllowed = _skinBelowL2 || _level <= AnimationLodLevel.Reduced;
            if (skinAllowed)
            {
                if (_gpuSkinner != null && _gpuSkinner.IsReady)
                {
                    _gpuSkinner.Apply();
                }
                else if (_skinner != null)
                {
                    _skinner.Apply();
                }
            }

            if (_psd != null)
            {
                _psd.Apply();
            }
        }

        private void LateUpdate()
        {
            Apply();
        }

        private void Awake()
        {
            if (_psd == null)
            {
                _psd = GetComponent<PsdBlendShapeApplier>();
            }

            if (_skinner == null)
            {
                _skinner = GetComponent<DualQuaternionMeshSkinner>();
            }

            if (_gpuSkinner == null)
            {
                _gpuSkinner = GetComponent<AnimationGpuDeformationSkinner>();
            }

            Bind(_psd, _skinner, _gpuSkinner);
        }
    }
}
