using System;
using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Procedural
{
    /// <summary>
    /// 程序化波形类型。
    /// </summary>
    public enum ProceduralWaveType
    {
        /// <summary>正弦。</summary>
        Sine,

        /// <summary>脉冲（指数衰减的尖峰）。</summary>
        Pulse,

        /// <summary>弹簧（二阶系统步进，需状态）。</summary>
        Spring,

        /// <summary>Perlin 噪声。</summary>
        Perlin,
    }

    /// <summary>
    /// 程序化波形参数与求值。
    /// </summary>
    public struct ProceduralWave
    {
        /// <summary>波形类型。</summary>
        public ProceduralWaveType Type;

        /// <summary>频率（Hz）。</summary>
        public double Frequency;

        /// <summary>振幅。</summary>
        public double Amplitude;

        /// <summary>相位偏移（弧度）。</summary>
        public double Phase;

        /// <summary>脉冲衰减系数（仅 Pulse 使用）。</summary>
        public double Decay;

        /// <summary>基线偏移。</summary>
        public double Offset;

        /// <summary>构造正弦波。</summary>
        public static ProceduralWave Sine(double frequency, double amplitude, double phase = 0d)
        {
            return new ProceduralWave
            {
                Type = ProceduralWaveType.Sine,
                Frequency = frequency,
                Amplitude = amplitude,
                Phase = phase,
            };
        }

        /// <summary>构造脉冲波。</summary>
        public static ProceduralWave Pulse(double frequency, double amplitude, double decay = 8d)
        {
            return new ProceduralWave
            {
                Type = ProceduralWaveType.Pulse,
                Frequency = frequency,
                Amplitude = amplitude,
                Decay = decay,
            };
        }

        /// <summary>构造 Perlin 波。</summary>
        public static ProceduralWave Perlin(double frequency, double amplitude, double phase = 0d)
        {
            return new ProceduralWave
            {
                Type = ProceduralWaveType.Perlin,
                Frequency = frequency,
                Amplitude = amplitude,
                Phase = phase,
            };
        }

        /// <summary>
        /// 在时间 <paramref name="time"/> 处求值（Spring 类型请使用 <see cref="StepSpring"/>）。
        /// </summary>
        public double Evaluate(double time)
        {
            switch (Type)
            {
                case ProceduralWaveType.Sine:
                    return Offset + Math.Sin(time * Frequency * Math.PI * 2d + Phase) * Amplitude;
                case ProceduralWaveType.Pulse:
                    double cycle = time * Frequency;
                    double fractional = cycle - Math.Floor(cycle);
                    return Offset + Math.Exp(-fractional * Decay) * Amplitude;
                case ProceduralWaveType.Perlin:
                    return Offset + PerlinNoise.Noise(time * Frequency + Phase) * Amplitude;
                default:
                    return Offset;
            }
        }

        /// <summary>
        /// 弹簧步进（临界阻尼）。
        /// </summary>
        public static void StepSpring(ref double value, ref double velocity, double target, double stiffness, double deltaTime)
        {
            double omega = Math.Sqrt(Math.Max(1e-6d, stiffness));
            double x = value - target;
            double decay = Math.Exp(-omega * deltaTime);
            double newX = (x + (velocity + omega * x) * deltaTime) * decay;
            velocity = (velocity - (velocity + omega * x) * omega * deltaTime) * decay;
            value = target + newX;
        }
    }

    /// <summary>
    /// 一维 Perlin 噪声（确定性，无全局状态）。
    /// </summary>
    public static class PerlinNoise
    {
        /// <summary>
        /// 采样一维 Perlin 噪声，返回 [-1,1]。
        /// </summary>
        public static double Noise(double x)
        {
            int i = (int)Math.Floor(x);
            double f = x - i;
            double u = f * f * f * (f * (f * 6d - 15d) + 10d);
            double a = Hash(i);
            double b = Hash(i + 1);
            return (a + (b - a) * u) * -2d;
        }

        private static double Hash(int n)
        {
            unchecked
            {
                uint h = (uint)n;
                h = (h ^ 61u) ^ (h >> 16);
                h *= 9u;
                h ^= h >> 4;
                h *= 0x27d4eb2du;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777215d;
            }
        }
    }

    /// <summary>
    /// 受影响的骨骼通道。
    /// </summary>
    public enum ProceduralChannel
    {
        /// <summary>平移 X。</summary>
        TranslateX,

        /// <summary>平移 Y。</summary>
        TranslateY,

        /// <summary>平移 Z。</summary>
        TranslateZ,

        /// <summary>绕 X 旋转。</summary>
        RotateX,

        /// <summary>绕 Y 旋转。</summary>
        RotateY,

        /// <summary>绕 Z 旋转。</summary>
        RotateZ,
    }

    /// <summary>
    /// 单个骨骼通道的程序化叠加。
    /// </summary>
    public struct ProceduralBoneOffset
    {
        /// <summary>骨骼索引。</summary>
        public int BoneIndex;

        /// <summary>通道。</summary>
        public ProceduralChannel Channel;

        /// <summary>波形。</summary>
        public ProceduralWave Wave;
    }

    /// <summary>
    /// 程序化姿态输出：骨骼 + 通道 + 数值。
    /// </summary>
    public struct ProceduralSample
    {
        /// <summary>骨骼索引。</summary>
        public int BoneIndex;

        /// <summary>通道。</summary>
        public ProceduralChannel Channel;

        /// <summary>数值（米或弧度）。</summary>
        public double Value;
    }

    /// <summary>
    /// 程序化叠加栈：呼吸 / 后坐力 / 受击等，统一按 Additive 语义输出。
    /// </summary>
    public sealed class ProceduralAdditiveStack
    {
        private readonly List<ProceduralBoneOffset> _offsets = new List<ProceduralBoneOffset>();
        private readonly List<ProceduralSample> _samples = new List<ProceduralSample>();

        /// <summary>偏移定义。</summary>
        public IReadOnlyList<ProceduralBoneOffset> Offsets => _offsets;

        /// <summary>添加偏移。</summary>
        public void Add(in ProceduralBoneOffset offset)
        {
            _offsets.Add(offset);
        }

        /// <summary>清空。</summary>
        public void Clear()
        {
            _offsets.Clear();
        }

        /// <summary>
        /// 采样当前时刻的所有偏移。
        /// </summary>
        public IReadOnlyList<ProceduralSample> Sample(double time)
        {
            _samples.Clear();
            for (int i = 0; i < _offsets.Count; i++)
            {
                ProceduralBoneOffset offset = _offsets[i];
                _samples.Add(new ProceduralSample
                {
                    BoneIndex = offset.BoneIndex,
                    Channel = offset.Channel,
                    Value = offset.Wave.Evaluate(time),
                });
            }

            return _samples;
        }
    }

    /// <summary>
    /// 后坐力系统：脉冲累积 + 弹簧回正，身体与相机分离。
    /// </summary>
    public sealed class ProceduralRecoil
    {
        private double _rotation;
        private double _velocity;

        /// <summary>刚度。</summary>
        public double Stiffness = 120d;

        /// <summary>每次累积的旋转量（弧度）。</summary>
        public double KickRotation = 0.05d;

        /// <summary>当前旋转偏移。</summary>
        public double Rotation => _rotation;

        /// <summary>施加一次后坐力。</summary>
        public void Kick(int count = 1)
        {
            _rotation += KickRotation * count;
        }

        /// <summary>步进回正。</summary>
        public void Step(double deltaTime, double target = 0d)
        {
            ProceduralWave.StepSpring(ref _rotation, ref _velocity, target, Stiffness, deltaTime);
        }

        /// <summary>复位。</summary>
        public void Reset()
        {
            _rotation = 0d;
            _velocity = 0d;
        }
    }
}
