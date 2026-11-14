using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation.Additive;

namespace HN.Framework.Core.Level.Logic.Animation.Secondary
{
    /// <summary>
    /// 布料距离约束（XPBD）。
    /// </summary>
    public struct ClothConstraint
    {
        /// <summary>端点 A 粒子索引。</summary>
        public int A;

        /// <summary>端点 B 粒子索引。</summary>
        public int B;

        /// <summary>静止长度。</summary>
        public double RestLength;

        /// <summary>柔度（0 = 刚性；越大越软）。</summary>
        public double Compliance;

        /// <summary>构造。</summary>
        public ClothConstraint(int a, int b, double restLength, double compliance = 0d)
        {
            A = a;
            B = b;
            RestLength = restLength;
            Compliance = compliance;
        }
    }

    /// <summary>
    /// XPBD 布料求解（文档 22）：位置基 Verlet 积分 + 距离约束投影 + 胶囊/地面碰撞。
    /// </summary>
    /// <remarks>
    /// 与 <see cref="DynamicBoneChain"/> 一样是逻辑层纯数据实现（double），可直接搬到 Job。
    /// 默认 8 次迭代；无 GPU 路径（文档 22 的 CPU 默认路径）。
    /// </remarks>
    public sealed class ClothMesh
    {
        private readonly List<ClothConstraint> _constraints = new List<ClothConstraint>(64);
        private readonly List<double> _lambdas = new List<double>(64);

        /// <summary>粒子位置。</summary>
        public AnimationVector[] Particles = Array.Empty<AnimationVector>();

        /// <summary>上一帧粒子位置（Verlet）。</summary>
        public AnimationVector[] PreviousParticles = Array.Empty<AnimationVector>();

        /// <summary>逆质量（0 表示固定）。</summary>
        public double[] InverseMasses = Array.Empty<double>();

        /// <summary>重力加速度。</summary>
        public AnimationVector Gravity = new AnimationVector(0d, -9.81d, 0d);

        /// <summary>速度阻尼 [0,1)（每步保留比例）。</summary>
        public double Damping;

        /// <summary>迭代次数。</summary>
        public int Iterations = 8;

        /// <summary>约束数量。</summary>
        public int ConstraintCount
        {
            get { return _constraints.Count; }
        }

        /// <summary>粒子数量。</summary>
        public int ParticleCount
        {
            get { return Particles.Length; }
        }

        /// <summary>
        /// 重置为给定粒子与逆质量。
        /// </summary>
        public void Reset(AnimationVector[] particles, double[] inverseMasses = null)
        {
            Particles = particles ?? Array.Empty<AnimationVector>();
            InverseMasses = inverseMasses ?? new double[Particles.Length];
            if (inverseMasses == null)
            {
                for (int i = 0; i < InverseMasses.Length; i++)
                {
                    InverseMasses[i] = 1d;
                }
            }

            PreviousParticles = new AnimationVector[Particles.Length];
            Array.Copy(Particles, PreviousParticles, Particles.Length);
            ClearConstraints();
        }

        /// <summary>清空所有约束。</summary>
        public void ClearConstraints()
        {
            _constraints.Clear();
            _lambdas.Clear();
        }

        /// <summary>
        /// 按步长批量添加弯曲约束（a 与 a+stride），用于抵抗布料过度折叠。
        /// </summary>
        public int AddBendingConstraints(int stride = 2, double compliance = 0d)
        {
            if (stride <= 0)
            {
                return 0;
            }

            int added = 0;
            for (int i = 0; i + stride < Particles.Length; i++)
            {
                int before = _constraints.Count;
                AddConstraint(i, i + stride, compliance);
                if (_constraints.Count > before)
                {
                    added++;
                }
            }

            return added;
        }

        /// <summary>添加距离约束。</summary>
        public void AddConstraint(int a, int b, double compliance = 0d)
        {
            if (a < 0 || b < 0 || a >= Particles.Length || b >= Particles.Length || a == b)
            {
                return;
            }

            double rest = (Particles[a] - Particles[b]).Magnitude;
            _constraints.Add(new ClothConstraint(a, b, rest, compliance));
            _lambdas.Add(0d);
        }

        /// <summary>
        /// 推进一个时间步。
        /// </summary>
        /// <param name="deltaTime">时间步长（会被 <paramref name="maxDeltaTime"/> 夹紧）。</param>
        /// <param name="colliders">碰撞体列表。</param>
        /// <param name="particleRadius">粒子碰撞半径。</param>
        /// <param name="maxDeltaTime">最大时间步，避免低帧率爆炸。</param>
        public void Step(double deltaTime, IReadOnlyList<IDynamicBoneCollider> colliders = null, double particleRadius = 0.02d, double maxDeltaTime = 0.033d)
        {
            if (Particles.Length == 0 || deltaTime <= 0d)
            {
                return;
            }

            double dt = deltaTime > maxDeltaTime ? maxDeltaTime : deltaTime;
            double damping = Damping <= 0d ? 0d : (Damping > 0.99d ? 0.99d : Damping);

            Integrate(dt, damping);

            int iterations = Iterations < 1 ? 1 : Iterations;
            double inverseDtSquared = 1d / (dt * dt);

            for (int iteration = 0; iteration < iterations; iteration++)
            {
                SolveDistanceConstraints(inverseDtSquared);
                SolveCollisions(colliders, particleRadius);
            }

            for (int i = 0; i < _lambdas.Count; i++)
            {
                _lambdas[i] = 0d;
            }
        }

        private void Integrate(double dt, double damping)
        {
            AnimationVector acceleration = Gravity;
            double retain = 1d - damping;

            for (int i = 0; i < Particles.Length; i++)
            {
                if (InverseMasses[i] <= 0d)
                {
                    PreviousParticles[i] = Particles[i];
                    continue;
                }

                AnimationVector current = Particles[i];
                AnimationVector velocity = (current - PreviousParticles[i]) * retain;
                PreviousParticles[i] = current;
                Particles[i] = current + velocity + acceleration * (dt * dt);
            }
        }

        private void SolveDistanceConstraints(double inverseDtSquared)
        {
            for (int i = 0; i < _constraints.Count; i++)
            {
                ClothConstraint constraint = _constraints[i];
                double weightA = InverseMasses[constraint.A];
                double weightB = InverseMasses[constraint.B];
                double weightSum = weightA + weightB;
                if (weightSum <= 0d)
                {
                    continue;
                }

                AnimationVector delta = Particles[constraint.A] - Particles[constraint.B];
                double length = delta.Magnitude;
                if (length <= 1e-9d)
                {
                    continue;
                }

                double constraintValue = length - constraint.RestLength;
                double alpha = constraint.Compliance * inverseDtSquared;
                double lambda = _lambdas[i];
                double deltaLambda = (-constraintValue - alpha * lambda) / (weightSum + alpha);
                _lambdas[i] = lambda + deltaLambda;

                AnimationVector direction = delta * (1d / length);
                Particles[constraint.A] += direction * (deltaLambda * weightA);
                Particles[constraint.B] -= direction * (deltaLambda * weightB);
            }
        }

        private void SolveCollisions(IReadOnlyList<IDynamicBoneCollider> colliders, double particleRadius)
        {
            if (colliders == null || colliders.Count == 0)
            {
                return;
            }

            for (int i = 0; i < Particles.Length; i++)
            {
                if (InverseMasses[i] <= 0d)
                {
                    continue;
                }

                AnimationVector position = Particles[i];
                for (int c = 0; c < colliders.Count; c++)
                {
                    IDynamicBoneCollider collider = colliders[c];
                    if (collider == null)
                    {
                        continue;
                    }

                    collider.Resolve(ref position, particleRadius);
                }

                Particles[i] = position;
            }
        }

        /// <summary>
        /// 取粒子平均位置（调试/居中锚点用）。
        /// </summary>
        public AnimationVector ComputeCenter()
        {
            if (Particles.Length == 0)
            {
                return AnimationVector.Zero;
            }

            AnimationVector sum = AnimationVector.Zero;
            for (int i = 0; i < Particles.Length; i++)
            {
                sum += Particles[i];
            }

            return sum * (1d / Particles.Length);
        }
    }
}
