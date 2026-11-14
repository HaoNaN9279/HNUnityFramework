using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation.Additive;

namespace HN.Framework.Core.Level.Logic.Animation.ControlRig
{
    /// <summary>
    /// 编译后的单步求解指令（blittable，可直接放入 NativeArray 交给 Job）。
    /// </summary>
    public struct ControlRigPlanStep
    {
        /// <summary>控制点索引。</summary>
        public int ControlIndex;

        /// <summary>父控制点索引（-1 为根）。</summary>
        public int ParentIndex;

        /// <summary>空间。</summary>
        public ControlSpace Space;

        /// <summary>绑定骨骼索引（-1 表示纯控制器）。</summary>
        public int BoneIndex;
    }

    /// <summary>
    /// 编译后的求解计划：父级在前的步骤序列。
    /// </summary>
    public sealed class ControlRigPlan
    {
        /// <summary>求解步骤。</summary>
        public ControlRigPlanStep[] Steps = Array.Empty<ControlRigPlanStep>();

        /// <summary>步骤数量。</summary>
        public int Count
        {
            get { return Steps.Length; }
        }

        /// <summary>图中是否存在环（存在时保留原始顺序并跳过环上的父引用）。</summary>
        public bool HasCycle { get; internal set; }
    }

    /// <summary>
    /// ControlRig 编译器（文档 21）：把节点图编译成可顺序执行（可 Job 化）的求解计划，运行时只做 Forward Solve。
    /// </summary>
    public static class ControlRigCompiler
    {
        /// <summary>
        /// 编译节点图。
        /// </summary>
        public static ControlRigPlan Compile(ControlRigGraph graph)
        {
            var plan = new ControlRigPlan();
            if (graph == null || graph.Controls.Count == 0)
            {
                return plan;
            }

            int count = graph.Controls.Count;
            var state = new byte[count];
            var order = new List<int>(count);
            bool hasCycle = false;

            for (int i = 0; i < count; i++)
            {
                if (state[i] == 0)
                {
                    Visit(graph, i, state, order, ref hasCycle);
                }
            }

            if (hasCycle)
            {
                // 有环时退回定义顺序，保证仍可确定性求解
                order.Clear();
                for (int i = 0; i < count; i++)
                {
                    order.Add(i);
                }
            }

            var steps = new ControlRigPlanStep[order.Count];
            for (int i = 0; i < order.Count; i++)
            {
                int index = order[i];
                ControlRigControl control = graph.Controls[index];
                int parentIndex = control.ParentIndex;
                if (parentIndex < 0 || parentIndex >= count || parentIndex == index)
                {
                    parentIndex = -1;
                }
                else if (hasCycle)
                {
                    parentIndex = -1;
                }

                steps[i] = new ControlRigPlanStep
                {
                    ControlIndex = index,
                    ParentIndex = parentIndex,
                    Space = control.Space,
                    BoneIndex = control.BoneIndex,
                };
            }

            plan.Steps = steps;
            plan.HasCycle = hasCycle;
            return plan;
        }

        /// <summary>
        /// 按编译计划执行 Forward Solve（结果写回控制点世界变换）。
        /// </summary>
        /// <param name="plan">编译计划。</param>
        /// <param name="graph">控制点数据。</param>
        /// <param name="bonePositions">骨骼世界位置（Space=Bone 时使用，可为 null）。</param>
        /// <param name="boneRotations">骨骼世界旋转（Space=Bone 时使用，可为 null）。</param>
        public static void ForwardSolve(
            ControlRigPlan plan,
            ControlRigGraph graph,
            IReadOnlyList<AnimationVector> bonePositions = null,
            IReadOnlyList<AnimationQuaternion> boneRotations = null)
        {
            if (plan == null || graph == null || plan.Steps.Length == 0)
            {
                return;
            }

            var worldPositions = new Dictionary<int, AnimationVector>(plan.Steps.Length);
            var worldRotations = new Dictionary<int, AnimationQuaternion>(plan.Steps.Length);

            for (int i = 0; i < plan.Steps.Length; i++)
            {
                ControlRigPlanStep step = plan.Steps[i];
                if (step.ControlIndex < 0 || step.ControlIndex >= graph.Controls.Count)
                {
                    continue;
                }

                ControlRigControl control = graph.Controls[step.ControlIndex];
                AnimationQuaternion localRotation = control.LocalRotation.Normalized;

                if (step.Space == ControlSpace.Bone
                    && step.BoneIndex >= 0
                    && bonePositions != null
                    && boneRotations != null
                    && step.BoneIndex < bonePositions.Count
                    && step.BoneIndex < boneRotations.Count)
                {
                    AnimationQuaternion boneRotation = boneRotations[step.BoneIndex];
                    control.WorldPosition = bonePositions[step.BoneIndex] + AnimationQuaternion.Rotate(boneRotation, control.LocalPosition);
                    control.WorldRotation = AnimationQuaternion.Multiply(boneRotation, localRotation).Normalized;
                }
                else if (step.Space == ControlSpace.Parent
                    && worldPositions.TryGetValue(step.ParentIndex, out AnimationVector parentPosition)
                    && worldRotations.TryGetValue(step.ParentIndex, out AnimationQuaternion parentRotation))
                {
                    control.WorldPosition = parentPosition + AnimationQuaternion.Rotate(parentRotation, control.LocalPosition);
                    control.WorldRotation = AnimationQuaternion.Multiply(parentRotation, localRotation).Normalized;
                }
                else
                {
                    control.WorldPosition = control.LocalPosition;
                    control.WorldRotation = localRotation;
                }

                worldPositions[step.ControlIndex] = control.WorldPosition;
                worldRotations[step.ControlIndex] = control.WorldRotation;
            }
        }

        private static void Visit(ControlRigGraph graph, int index, byte[] state, List<int> order, ref bool hasCycle)
        {
            if (index < 0 || index >= graph.Controls.Count)
            {
                return;
            }

            if (state[index] == 2)
            {
                return;
            }

            if (state[index] == 1)
            {
                hasCycle = true;
                return;
            }

            state[index] = 1;
            int parent = graph.Controls[index].ParentIndex;
            if (graph.Controls[index].Space != ControlSpace.World && parent >= 0 && parent < graph.Controls.Count)
            {
                Visit(graph, parent, state, order, ref hasCycle);
            }

            state[index] = 2;
            order.Add(index);
        }
    }

    /// <summary>
    /// ControlRig 弹簧节点（文档 21 的 Spring）：向目标位置做阻尼临界弹簧逼近。
    /// </summary>
    public sealed class ControlRigSpring
    {
        /// <summary>刚度。</summary>
        public double Stiffness = 120d;

        /// <summary>阻尼。</summary>
        public double Damping = 18d;

        /// <summary>当前位置。</summary>
        public AnimationVector Position;

        /// <summary>当前速度。</summary>
        public AnimationVector Velocity;

        /// <summary>重置到给定位置并清空速度。</summary>
        public void Reset(AnimationVector position)
        {
            Position = position;
            Velocity = AnimationVector.Zero;
        }

        /// <summary>推进一帧并向目标收敛。</summary>
        public void Step(AnimationVector target, double deltaTime)
        {
            if (deltaTime <= 0d)
            {
                return;
            }

            double dt = deltaTime > 0.05d ? 0.05d : deltaTime;
            AnimationVector acceleration = (target - Position) * Stiffness - Velocity * Damping;
            Velocity += acceleration * dt;
            Position += Velocity * dt;
        }
    }
}
