using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.Rig;
using UnityEngine;

namespace HN.Framework.Unity.Level.View.Animation.Rig
{
    /// <summary>
    /// 运行时重定向驱动（文档 17：V4 运行时为辅）：把源骨架的本地旋转差传递到目标骨架。
    /// </summary>
    /// <remarks>
    /// 静态烘焙（导入期生成目标 clip）仍是主路径；本组件用于换装、动态骨架等无法预烘焙的场合。
    /// 源/目标对位姿态由资产管线注入（<see cref="RetargetPose"/> 使用只读集合，不参与 Unity 序列化）。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class AnimationRetargeterDriver : MonoBehaviour
    {
        [SerializeField] private Transform[] _sourceBones;
        [SerializeField] private Transform[] _targetBones;

        /// <summary>源对位姿态。</summary>
        public RetargetPose SourcePose { get; set; } = new RetargetPose();

        /// <summary>目标对位姿态。</summary>
        public RetargetPose TargetPose { get; set; } = new RetargetPose();

        /// <summary>源骨骼。</summary>
        public Transform[] SourceBones
        {
            get => _sourceBones;
            set => _sourceBones = value;
        }

        /// <summary>目标骨骼。</summary>
        public Transform[] TargetBones
        {
            get => _targetBones;
            set => _targetBones = value;
        }

        /// <summary>可传递的骨骼数（取源/目标较小长度）。</summary>
        public int BoneCount => _sourceBones == null || _targetBones == null
            ? 0
            : Mathf.Min(_sourceBones.Length, _targetBones.Length);

        /// <summary>
        /// 执行一次旋转传递：<c>target = refTgt ⊗ (conj(refSrc) ⊗ src)</c>。
        /// </summary>
        /// <returns>实际写入的目标骨骼数。</returns>
        public int Apply()
        {
            int count = BoneCount;
            for (int i = 0; i < count; i++)
            {
                Transform source = _sourceBones[i];
                Transform target = _targetBones[i];
                if (source == null || target == null)
                {
                    continue;
                }

                AnimationQuaternion sourceLocal = ToQuaternion(source.localRotation);
                AnimationQuaternion delta = AnimationQuaternion.Multiply(SourcePose.GetRotation(i).Conjugate.Normalized,
                    sourceLocal.Normalized);
                AnimationQuaternion result = AnimationQuaternion.Multiply(TargetPose.GetRotation(i), delta).Normalized;
                target.localRotation = ToQuaternion(result);
            }

            return count;
        }

        private void LateUpdate()
        {
            Apply();
        }

        private static AnimationQuaternion ToQuaternion(in Quaternion value)
        {
            return new AnimationQuaternion(value.x, value.y, value.z, value.w);
        }

        private static Quaternion ToQuaternion(in AnimationQuaternion value)
        {
            return new Quaternion((float)value.X, (float)value.Y, (float)value.Z, (float)value.W);
        }
    }
}
