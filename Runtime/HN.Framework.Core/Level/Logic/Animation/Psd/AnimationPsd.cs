using System;
using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Psd
{
    /// <summary>
    /// PSD 关键姿态：一组驱动骨骼角度对应一组目标姿态偏移。
    /// </summary>
    public struct PsdKeyPose
    {
        /// <summary>驱动关节值。</summary>
        public double[] DriverValues;

        /// <summary>目标姿态（关节旋转偏移，按关节索引排列）。</summary>
        public double[] TargetPose;

        /// <summary>构造。</summary>
        public PsdKeyPose(double[] driverValues, double[] targetPose)
        {
            DriverValues = driverValues;
            TargetPose = targetPose;
        }
    }

    /// <summary>
    /// PSD 插值器：以若干驱动关节角度为输入，用 RBF 权重混合关键姿态。
    /// </summary>
    public sealed class PsdInterpolator
    {
        /// <summary>插值器哈希。</summary>
        public int Hash;

        /// <summary>驱动关节索引集合。</summary>
        public int[] DriverJoints = Array.Empty<int>();

        /// <summary>RBF 半径。</summary>
        public double Radius = 1d;

        /// <summary>关键姿态集合。</summary>
        public readonly List<PsdKeyPose> Keys = new List<PsdKeyPose>();

        /// <summary>添加关键姿态。</summary>
        public void AddKey(double[] driverValues, double[] targetPose)
        {
            Keys.Add(new PsdKeyPose(driverValues, targetPose));
        }
    }

    /// <summary>
    /// 校正形状：把 PSD 输出映射到 BlendShape 或骨骼 delta。
    /// </summary>
    public struct CorrectiveShape
    {
        /// <summary>关联的插值器索引。</summary>
        public int InterpolatorIndex;

        /// <summary>BlendShape 索引（-1 表示走骨骼 delta 路径）。</summary>
        public int BlendShapeIndex;

        /// <summary>强度缩放。</summary>
        public double Scale;

        /// <summary>激活阈值（权重低于该值忽略）。</summary>
        public double Threshold;
    }

    /// <summary>
    /// PSD 配置。
    /// </summary>
    public sealed class PsdConfig
    {
        /// <summary>配置哈希。</summary>
        public int Hash;

        /// <summary>名称。</summary>
        public string Name;

        /// <summary>插值器列表。</summary>
        public readonly List<PsdInterpolator> Interpolators = new List<PsdInterpolator>();

        /// <summary>校正形状列表。</summary>
        public readonly List<CorrectiveShape> CorrectiveShapes = new List<CorrectiveShape>();
    }

    /// <summary>
    /// PSD 求值：计算 RBF 权重并合成姿态偏移 / BlendShape 权重。
    /// </summary>
    public static class PsdEvaluator
    {
        /// <summary>
        /// 计算单个插值器的 RBF 权重（归一化）。
        /// </summary>
        /// <param name="interpolator">插值器。</param>
        /// <param name="jointValues">关节值（按关节索引查表）。</param>
        /// <param name="weights">输出权重（长度 = 关键姿态数）。</param>
        public static void ComputeWeights(PsdInterpolator interpolator, IReadOnlyList<double> jointValues, double[] weights)
        {
            int count = interpolator.Keys.Count;
            double radius = Math.Max(1e-6d, interpolator.Radius);
            double sum = 0d;

            for (int i = 0; i < count; i++)
            {
                PsdKeyPose key = interpolator.Keys[i];
                double distanceSq = 0d;
                int driverCount = Math.Min(interpolator.DriverJoints.Length, key.DriverValues.Length);
                for (int d = 0; d < driverCount; d++)
                {
                    int joint = interpolator.DriverJoints[d];
                    double current = joint >= 0 && joint < jointValues.Count ? jointValues[joint] : 0d;
                    double diff = current - key.DriverValues[d];
                    distanceSq += diff * diff;
                }

                // 逆二次 RBF，距离为 0 时退化为只取该关键姿态
                double weight = 1d / (distanceSq / (radius * radius) + 1e-8d);
                weights[i] = weight;
                sum += weight;
            }

            if (sum <= 0d)
            {
                for (int i = 0; i < count; i++)
                {
                    weights[i] = 0d;
                }

                return;
            }

            for (int i = 0; i < count; i++)
            {
                weights[i] /= sum;
            }
        }

        /// <summary>
        /// 合成姿态偏移（按权重加权平均）。结果写入 <paramref name="poseOutput"/>。
        /// </summary>
        public static void EvaluatePose(PsdInterpolator interpolator, IReadOnlyList<double> jointValues, double[] poseOutput)
        {
            int count = interpolator.Keys.Count;
            if (count == 0)
            {
                return;
            }

            double[] weights = new double[count];
            ComputeWeights(interpolator, jointValues, weights);

            for (int i = 0; i < poseOutput.Length; i++)
            {
                poseOutput[i] = 0d;
            }

            for (int k = 0; k < count; k++)
            {
                double w = weights[k];
                if (w <= 1e-6d)
                {
                    continue;
                }

                double[] target = interpolator.Keys[k].TargetPose;
                int length = Math.Min(poseOutput.Length, target.Length);
                for (int i = 0; i < length; i++)
                {
                    poseOutput[i] += target[i] * w;
                }
            }
        }

        /// <summary>
        /// 计算 BlendShape 校正权重。
        /// </summary>
        public static void EvaluateCorrectiveShapes(PsdConfig config, IReadOnlyList<double> jointValues, IDictionary<int, double> blendShapeWeights)
        {
            for (int i = 0; i < config.CorrectiveShapes.Count; i++)
            {
                CorrectiveShape shape = config.CorrectiveShapes[i];
                if (shape.InterpolatorIndex < 0 || shape.InterpolatorIndex >= config.Interpolators.Count)
                {
                    continue;
                }

                PsdInterpolator interpolator = config.Interpolators[shape.InterpolatorIndex];
                double[] weights = new double[interpolator.Keys.Count];
                ComputeWeights(interpolator, jointValues, weights);

                // 取最大权重作为该校正形状的激活度
                double max = 0d;
                for (int k = 0; k < weights.Length; k++)
                {
                    if (weights[k] > max)
                    {
                        max = weights[k];
                    }
                }

                if (max <= shape.Threshold || shape.BlendShapeIndex < 0)
                {
                    continue;
                }

                blendShapeWeights.TryGetValue(shape.BlendShapeIndex, out double existing);
                blendShapeWeights[shape.BlendShapeIndex] = existing + max * shape.Scale;
            }
        }

        /// <summary>
        /// 计算全部校正形状的权重（SoA 输出，路径 A/B/C 共用）。
        /// </summary>
        /// <param name="config">PSD 配置。</param>
        /// <param name="jointValues">驱动关节值。</param>
        /// <param name="shapeWeights">输出数组，长度应不小于 <see cref="PsdConfig.CorrectiveShapes"/> 数量。</param>
        /// <remarks>同一插值器的 RBF 权重每帧只算一次；结果已按 <c>Scale</c> 缩放并夹到 [0,1]。</remarks>
        public static void ComputeShapeWeights(PsdConfig config, IReadOnlyList<double> jointValues, double[] shapeWeights)
        {
            if (config == null || shapeWeights == null)
            {
                return;
            }

            int shapeCount = Math.Min(config.CorrectiveShapes.Count, shapeWeights.Length);
            for (int i = 0; i < shapeWeights.Length; i++)
            {
                shapeWeights[i] = 0d;
            }

            for (int i = 0; i < shapeCount; i++)
            {
                CorrectiveShape shape = config.CorrectiveShapes[i];
                if (shape.InterpolatorIndex < 0 || shape.InterpolatorIndex >= config.Interpolators.Count)
                {
                    continue;
                }

                PsdInterpolator interpolator = config.Interpolators[shape.InterpolatorIndex];
                int keyCount = interpolator.Keys.Count;
                if (keyCount == 0)
                {
                    continue;
                }

                double[] weights = new double[keyCount];
                ComputeWeights(interpolator, jointValues, weights);

                double max = 0d;
                for (int k = 0; k < keyCount; k++)
                {
                    if (weights[k] > max)
                    {
                        max = weights[k];
                    }
                }

                if (max <= shape.Threshold)
                {
                    continue;
                }

                double scaled = max * shape.Scale;
                shapeWeights[i] = scaled > 1d ? 1d : scaled;
            }
        }
    }
}
