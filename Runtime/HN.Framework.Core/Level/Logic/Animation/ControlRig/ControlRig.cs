using System;
using System.Collections.Generic;
using System.IO;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Graph;

namespace HN.Framework.Core.Level.Logic.Animation.ControlRig
{
    /// <summary>
    /// 控制点空间。
    /// </summary>
    public enum ControlSpace
    {
        /// <summary>世界空间。</summary>
        World,

        /// <summary>父控制点空间。</summary>
        Parent,

        /// <summary>骨骼空间。</summary>
        Bone,
    }

    /// <summary>
    /// 控制点定义：编辑器里拖拽的手柄，运行时只做 Forward Solve。
    /// </summary>
    public sealed class ControlRigControl
    {
        /// <summary>控制点名。</summary>
        public string Name;

        /// <summary>父控制点索引（-1 为根）。</summary>
        public int ParentIndex = -1;

        /// <summary>空间。</summary>
        public ControlSpace Space = ControlSpace.World;

        /// <summary>绑定的骨骼索引（-1 表示纯控制器）。</summary>
        public int BoneIndex = -1;

        /// <summary>本地位置。</summary>
        public AnimationVector LocalPosition;

        /// <summary>本地旋转。</summary>
        public AnimationQuaternion LocalRotation = AnimationQuaternion.Identity;

        /// <summary>世界位置（Forward Solve 后写回）。</summary>
        public AnimationVector WorldPosition;

        /// <summary>世界旋转（Forward Solve 后写回）。</summary>
        public AnimationQuaternion WorldRotation = AnimationQuaternion.Identity;

        /// <summary>是否可见（仅编辑器语义）。</summary>
        public bool Visible = true;
    }

    /// <summary>
    /// ControlRig 节点图：在通用 <see cref="GraphData"/> 之上携带控制点列表。
    /// </summary>
    public class ControlRigGraph : GraphData
    {
        /// <summary>控制点列表。</summary>
        public List<ControlRigControl> Controls { get; set; } = new List<ControlRigControl>();

        /// <summary>构造空图。</summary>
        public ControlRigGraph()
        {
        }

        /// <summary>
        /// 以标识与名称构造图。
        /// </summary>
        /// <param name="id">图标识。</param>
        /// <param name="name">图名称。</param>
        public ControlRigGraph(string id, string name = "") : base(id, name)
        {
        }

        /// <summary>添加控制点并返回索引。</summary>
        public int AddControl(ControlRigControl control)
        {
            Controls.Add(control);
            return Controls.Count - 1;
        }

        /// <inheritdoc />
        protected internal override void WriteExtra(BinaryWriter writer)
        {
            writer.Write(Controls.Count);
            for (int i = 0; i < Controls.Count; i++)
            {
                ControlRigControl control = Controls[i];
                writer.Write(control.Name ?? string.Empty);
                writer.Write(control.ParentIndex);
                writer.Write((byte)control.Space);
                writer.Write(control.BoneIndex);
                writer.Write(control.LocalPosition.X);
                writer.Write(control.LocalPosition.Y);
                writer.Write(control.LocalPosition.Z);
                writer.Write(control.LocalRotation.X);
                writer.Write(control.LocalRotation.Y);
                writer.Write(control.LocalRotation.Z);
                writer.Write(control.LocalRotation.W);
                writer.Write(control.Visible);
            }
        }

        /// <inheritdoc />
        protected internal override void ReadExtra(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            Controls.Clear();
            for (int i = 0; i < count; i++)
            {
                var control = new ControlRigControl
                {
                    Name = reader.ReadString(),
                    ParentIndex = reader.ReadInt32(),
                    Space = (ControlSpace)reader.ReadByte(),
                    BoneIndex = reader.ReadInt32(),
                    LocalPosition = new AnimationVector(reader.ReadDouble(), reader.ReadDouble(), reader.ReadDouble()),
                    LocalRotation = new AnimationQuaternion(
                        reader.ReadDouble(),
                        reader.ReadDouble(),
                        reader.ReadDouble(),
                        reader.ReadDouble()),
                    Visible = reader.ReadBoolean(),
                };

                Controls.Add(control);
            }
        }
    }

    /// <summary>
    /// ControlRig 正向求解：按父级顺序把控制点本地位置累积成世界位置。
    /// </summary>
    public static class ControlRigEvaluator
    {
        /// <summary>
        /// Forward Solve。控制点需按父级在前的顺序排列。
        /// </summary>
        public static void ForwardSolve(ControlRigGraph graph)
        {
            if (graph == null)
            {
                return;
            }

            for (int i = 0; i < graph.Controls.Count; i++)
            {
                ControlRigControl control = graph.Controls[i];
                if (control.Space == ControlSpace.World || control.ParentIndex < 0 || control.ParentIndex >= i)
                {
                    control.WorldPosition = control.LocalPosition;
                    control.WorldRotation = control.LocalRotation.Normalized;
                    continue;
                }

                ControlRigControl parent = graph.Controls[control.ParentIndex];
                AnimationQuaternion parentRotation = parent.WorldRotation.Normalized;
                control.WorldPosition = parent.WorldPosition + AnimationQuaternion.Rotate(parentRotation, control.LocalPosition);
                control.WorldRotation = AnimationQuaternion.Multiply(parentRotation, control.LocalRotation.Normalized).Normalized;
            }
        }
    }
}
