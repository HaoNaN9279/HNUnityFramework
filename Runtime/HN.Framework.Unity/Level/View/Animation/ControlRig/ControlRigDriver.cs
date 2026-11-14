using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.ControlRig;
using UnityEngine;

namespace HN.Framework.Unity.Level.View.Animation.ControlRig
{
    /// <summary>
    /// ControlRig 运行时驱动：把逻辑层的控制层级（<see cref="ControlRigGraph"/>）编译为求解计划，
    /// 每帧解算后把世界变换写回对应的控制目标节点。
    /// </summary>
    /// <remarks>
    /// 求解始终走 <see cref="ControlRigCompiler"/> 的拓扑顺序版本，保证父控制点先于子控制点求值；
    /// 控制层级只在 <see cref="SetGraph"/>/<see cref="Rebuild"/> 时编译，避免每帧分配。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class ControlRigDriver : MonoBehaviour
    {
        [Tooltip("参与骨骼空间求解的骨骼，索引与 IKRig/控制点的 BoneIndex 对应")]
        [SerializeField] private Transform[] _bones = Array.Empty<Transform>();

        [Tooltip("控制目标节点，索引与控制点索引一一对应；可为空表示只求值不写回")]
        [SerializeField] private Transform[] _controlTargets = Array.Empty<Transform>();

        private ControlRigGraph _graph;
        private ControlRigPlan _plan;

        private AnimationVector[] _bonePositions = Array.Empty<AnimationVector>();
        private AnimationQuaternion[] _boneRotations = Array.Empty<AnimationQuaternion>();

        /// <summary>当前控制层级，未设置时为 null。</summary>
        public ControlRigGraph Graph => _graph;

        /// <summary>当前求解计划，未编译时为 null。</summary>
        public ControlRigPlan Plan => _plan;

        /// <summary>求解所用的骨骼数组。</summary>
        public Transform[] Bones
        {
            get => _bones;
            set
            {
                _bones = value ?? Array.Empty<Transform>();
                Rebuild();
            }
        }

        /// <summary>控制目标节点数组。</summary>
        public Transform[] ControlTargets
        {
            get => _controlTargets;
            set => _controlTargets = value ?? Array.Empty<Transform>();
        }

        /// <summary>设置控制层级并编译求解计划。</summary>
        public void SetGraph(ControlRigGraph graph)
        {
            _graph = graph;
            Rebuild();
        }

        /// <summary>按当前层级重新编译求解计划。</summary>
        public void Rebuild()
        {
            _plan = _graph != null ? ControlRigCompiler.Compile(_graph) : null;

            int boneCount = _bones.Length;
            if (_bonePositions.Length != boneCount)
            {
                _bonePositions = new AnimationVector[boneCount];
                _boneRotations = new AnimationQuaternion[boneCount];
            }
        }

        /// <summary>
        /// 解算一次并把结果写回控制目标节点。
        /// </summary>
        /// <returns>是否完成解算（无层级或计划为空时返回 false）。</returns>
        public bool Solve()
        {
            if (_graph == null)
            {
                return false;
            }

            if (_plan == null)
            {
                Rebuild();
            }

            if (_plan == null)
            {
                return false;
            }

            for (int i = 0; i < _bonePositions.Length; i++)
            {
                Transform bone = _bones[i];
                if (bone == null)
                {
                    _bonePositions[i] = AnimationVector.Zero;
                    _boneRotations[i] = AnimationQuaternion.Identity;
                    continue;
                }

                Vector3 position = bone.position;
                Quaternion rotation = bone.rotation;
                _bonePositions[i] = new AnimationVector(position.x, position.y, position.z);
                _boneRotations[i] = new AnimationQuaternion(rotation.x, rotation.y, rotation.z, rotation.w);
            }

            ControlRigCompiler.ForwardSolve(_plan, _graph, _bonePositions, _boneRotations);

            IReadOnlyList<ControlRigControl> controls = _graph.Controls;
            for (int i = 0; i < controls.Count && i < _controlTargets.Length; i++)
            {
                Transform target = _controlTargets[i];
                if (target == null)
                {
                    continue;
                }

                ControlRigControl control = controls[i];
                AnimationVector worldPosition = control.WorldPosition;
                AnimationQuaternion worldRotation = control.WorldRotation;

                target.SetPositionAndRotation(
                    new Vector3((float)worldPosition.X, (float)worldPosition.Y, (float)worldPosition.Z),
                    new Quaternion((float)worldRotation.X, (float)worldRotation.Y, (float)worldRotation.Z, (float)worldRotation.W));
            }

            return true;
        }

        private void LateUpdate()
        {
            Solve();
        }
    }
}
