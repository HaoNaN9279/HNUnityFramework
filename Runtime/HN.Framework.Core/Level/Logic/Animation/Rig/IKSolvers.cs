using System;

namespace HN.Framework.Core.Level.Logic.Animation.Rig
{
    /// <summary>
    /// 纯数学 IK 解算器：只操作位置/方向，不依赖引擎变换，便于逻辑层单测。
    /// 表现层（P3）在 <c>IAnimationJob</c> 中复用同样的解法。
    /// </summary>
    public static class IKSolvers
    {
        private const double Epsilon = 1e-6d;

        /// <summary>
        /// 双骨骼 IK（上臂-前臂 / 大腿-小腿），余弦定理解算，极向量固定肘/膝朝向。
        /// </summary>
        /// <param name="root">根关节世界位置（固定）。</param>
        /// <param name="mid">中间关节当前世界位置。</param>
        /// <param name="end">末端关节当前世界位置。</param>
        /// <param name="target">目标世界位置。</param>
        /// <param name="pole">极向量（世界空间，仅方向有意义）。</param>
        /// <param name="weight">混合权重 [0,1]。</param>
        /// <param name="newMid">解算后的中间关节位置。</param>
        /// <param name="newEnd">解算后的末端关节位置。</param>
        public static bool SolveTwoBone(
            AnimationVector root,
            AnimationVector mid,
            AnimationVector end,
            AnimationVector target,
            AnimationVector pole,
            double weight,
            out AnimationVector newMid,
            out AnimationVector newEnd)
        {
            newMid = mid;
            newEnd = end;

            double upper = AnimationVector.Distance(root, mid);
            double lower = AnimationVector.Distance(mid, end);
            if (upper <= Epsilon || lower <= Epsilon)
            {
                return false;
            }

            AnimationVector toTarget = target - root;
            double distance = toTarget.Magnitude;
            if (distance <= Epsilon)
            {
                return false;
            }

            AnimationVector forward = toTarget * (1d / distance);

            // 目标超出可及范围时沿方向夹紧
            double reach = upper + lower;
            double minReach = Math.Abs(upper - lower);
            double clamped = Math.Min(Math.Max(distance, minReach + Epsilon), reach - Epsilon);

            double cosRoot = (upper * upper + clamped * clamped - lower * lower) / (2d * upper * clamped);
            cosRoot = Math.Max(-1d, Math.Min(1d, cosRoot));
            double angle = Math.Acos(cosRoot);

            // 极向量在垂直前向平面上的投影，决定肘/膝弯曲方向
            AnimationVector poleDir = pole - forward * AnimationVector.Dot(pole, forward);
            if (poleDir.SqrMagnitude <= Epsilon)
            {
                AnimationVector fallback = Math.Abs(forward.Y) < 0.9d ? AnimationVector.Up : AnimationVector.Forward;
                poleDir = fallback - forward * AnimationVector.Dot(fallback, forward);
            }

            poleDir = poleDir.Normalized;

            AnimationVector solvedMid = root + (forward * Math.Cos(angle) + poleDir * Math.Sin(angle)) * upper;
            AnimationVector solvedEndDir = (root + forward * clamped) - solvedMid;
            if (solvedEndDir.SqrMagnitude <= Epsilon)
            {
                return false;
            }

            AnimationVector solvedEnd = solvedMid + solvedEndDir.Normalized * lower;

            double w = Clamp01(weight);
            newMid = AnimationVector.Lerp(mid, solvedMid, w);
            newEnd = AnimationVector.Lerp(end, solvedEnd, w);
            return true;
        }

        /// <summary>
        /// FABRIK 迭代解算：链根部固定，末端尽量趋近目标，同时保持各段长度。
        /// </summary>
        /// <param name="positions">关节位置数组（长度 = 关节数），原地修改。</param>
        /// <param name="target">末端目标位置。</param>
        /// <param name="iterations">迭代次数（默认 10）。</param>
        /// <param name="tolerance">收敛容差（米，默认 1e-3）。</param>
        /// <returns>是否收敛。</returns>
        public static bool SolveFabrik(AnimationVector[] positions, AnimationVector target, int iterations = 10, double tolerance = 1e-3d)
        {
            if (positions == null || positions.Length < 2)
            {
                return false;
            }

            int count = positions.Length;
            double[] lengths = new double[count - 1];
            double total = 0d;
            for (int i = 0; i < count - 1; i++)
            {
                lengths[i] = AnimationVector.Distance(positions[i], positions[i + 1]);
                total += lengths[i];
            }

            AnimationVector root = positions[0];
            if (AnimationVector.Distance(root, target) > total)
            {
                // 不可达：沿直线伸展
                AnimationVector dir = (target - root).Normalized;
                for (int i = 1; i < count; i++)
                {
                    positions[i] = positions[i - 1] + dir * lengths[i - 1];
                }

                return false;
            }

            for (int iteration = 0; iteration < iterations; iteration++)
            {
                if (AnimationVector.Distance(positions[count - 1], target) <= tolerance)
                {
                    return true;
                }

                // 反向：末端对齐目标
                positions[count - 1] = target;
                for (int i = count - 2; i >= 0; i--)
                {
                    AnimationVector dir = (positions[i] - positions[i + 1]);
                    double length = dir.Magnitude;
                    dir = length <= Epsilon ? AnimationVector.Forward : dir * (1d / length);
                    positions[i] = positions[i + 1] + dir * lengths[i];
                }

                // 正向：根部回归原位
                positions[0] = root;
                for (int i = 1; i < count; i++)
                {
                    AnimationVector dir = (positions[i] - positions[i - 1]);
                    double length = dir.Magnitude;
                    dir = length <= Epsilon ? AnimationVector.Forward : dir * (1d / length);
                    positions[i] = positions[i - 1] + dir * lengths[i - 1];
                }
            }

            return AnimationVector.Distance(positions[count - 1], target) <= tolerance;
        }

        /// <summary>
        /// 瞄准 IK 的方向限幅：从当前前向朝目标方向旋转，但不超过 <paramref name="maxAngle"/>。
        /// </summary>
        /// <param name="forward">当前前向（已归一化）。</param>
        /// <param name="toTarget">指向目标的方向（未归一化亦可）。</param>
        /// <param name="maxAngle">最大旋转角（弧度）。</param>
        /// <returns>限幅后的前向。</returns>
        public static AnimationVector SolveAim(AnimationVector forward, AnimationVector toTarget, double maxAngle)
        {
            AnimationVector from = forward.Normalized;
            AnimationVector to = toTarget.Normalized;
            if (from.SqrMagnitude <= Epsilon || to.SqrMagnitude <= Epsilon)
            {
                return from;
            }

            double cos = Math.Max(-1d, Math.Min(1d, AnimationVector.Dot(from, to)));
            double angle = Math.Acos(cos);
            if (angle <= maxAngle || angle <= Epsilon)
            {
                return to;
            }

            AnimationVector axis = AnimationVector.Cross(from, to);
            if (axis.SqrMagnitude <= Epsilon)
            {
                return from;
            }

            // 取垂直基向量，在平面内插值
            AnimationVector perpendicular = axis.Normalized;
            double clamped = Math.Max(0d, maxAngle);
            AnimationVector rotated = from * Math.Cos(clamped) + perpendicular * Math.Sin(clamped);
            return rotated.Normalized;
        }

        /// <summary>
        /// 脚部 IK 的骨盆下沉量：取较低脚的高度差，并受最大下沉量约束。
        /// </summary>
        /// <param name="leftDelta">左脚相对当前高度的位移（负值表示脚在地面以下需要抬升骨盆）。</param>
        /// <param name="rightDelta">右脚相对当前高度的位移。</param>
        /// <param name="maxDrop">允许的最大骨盆下沉/抬升量（米）。</param>
        /// <returns>骨盆沿 Y 的修正量。</returns>
        public static double SolveFootPelvisOffset(double leftDelta, double rightDelta, double maxDrop)
        {
            // 取两者中「需要最低下沉」的那个（即更负的值），让双脚都尽量贴地
            double lowest = Math.Min(leftDelta, rightDelta);
            double clamped = Math.Max(-Math.Abs(maxDrop), Math.Min(Math.Abs(maxDrop), lowest));
            return clamped;
        }

        /// <summary>
        /// 身体 IK：单目标 XPBD 位置约束松弛（用于骨盆/脊柱朝向目标靠拢）。
        /// </summary>
        /// <param name="positions">关节世界位置数组，原地修改。</param>
        /// <param name="affectedBone">受影响的骨骼索引。</param>
        /// <param name="target">目标位置。</param>
        /// <param name="weight">松弛权重 [0,1]。</param>
        /// <param name="iterations">迭代次数。</param>
        public static void SolveBodyIK(AnimationVector[] positions, int affectedBone, AnimationVector target, double weight, int iterations = 12)
        {
            if (positions == null || affectedBone < 0 || affectedBone >= positions.Length)
            {
                return;
            }

            double w = Clamp01(weight);
            if (w <= 0d)
            {
                return;
            }

            int count = Math.Max(1, iterations);
            for (int i = 0; i < count; i++)
            {
                AnimationVector current = positions[affectedBone];
                positions[affectedBone] = AnimationVector.Lerp(current, target, w / count);
            }
        }

        private static double Clamp01(double value)
        {
            if (value < 0d)
            {
                return 0d;
            }

            return value > 1d ? 1d : value;
        }
    }
}
