using System;
using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Secondary
{
    /// <summary>
    /// 弹簧骨骼参数。
    /// </summary>
    public sealed class DynamicBoneParams
    {
        /// <summary>刚度（回正力度）。</summary>
        public double Stiffness = 0.1d;

        /// <summary>阻尼 [0,1]，越大越不易抖动。</summary>
        public double Damping = 0.1d;

        /// <summary>重力加速度。</summary>
        public AnimationVector Gravity = new AnimationVector(0d, -9.81d, 0d);

        /// <summary>惯性系数。</summary>
        public double Inertia = 0.5d;

        /// <summary>风力（世界空间）。</summary>
        public AnimationVector Wind = AnimationVector.Zero;

        /// <summary>每段最大偏转角（弧度，0 表示不限）。</summary>
        public double MaxAngle = 0d;

        /// <summary>时间步上限，避免大 dt 抖动。</summary>
        public double MaxDeltaTime = 1d / 30d;
    }

    /// <summary>
    /// 动态骨骼碰撞体契约。
    /// </summary>
    public interface IDynamicBoneCollider
    {
        /// <summary>
        /// 把关节位置推出碰撞体。
        /// </summary>
        void Resolve(ref AnimationVector position, double radius);
    }

    /// <summary>
    /// 球形碰撞体。
    /// </summary>
    public sealed class SphereBoneCollider : IDynamicBoneCollider
    {
        /// <summary>球心。</summary>
        public AnimationVector Center;

        /// <summary>球半径。</summary>
        public double Radius;

        /// <inheritdoc />
        public void Resolve(ref AnimationVector position, double radius)
        {
            AnimationVector delta = position - Center;
            double distance = delta.Magnitude;
            double minDistance = Radius + radius;
            if (distance >= minDistance || distance <= 1e-9d)
            {
                return;
            }

            position = Center + delta * (minDistance / distance);
        }
    }

    /// <summary>
    /// 地面碰撞体（沿 Y 轴平面）。
    /// </summary>
    public sealed class GroundBoneCollider : IDynamicBoneCollider
    {
        /// <summary>地面高度。</summary>
        public double Height;

        /// <inheritdoc />
        public void Resolve(ref AnimationVector position, double radius)
        {
            double minY = Height + radius;
            if (position.Y < minY)
            {
                position.Y = minY;
            }
        }
    }

    /// <summary>
    /// Verlet 积分动态骨骼链（头发、尾巴、飘带、挂饰）。
    /// </summary>
    public sealed class DynamicBoneChain
    {
        private AnimationVector[] _positions = Array.Empty<AnimationVector>();
        private AnimationVector[] _previous = Array.Empty<AnimationVector>();
        private double[] _lengths = Array.Empty<double>();
        private AnimationVector[] _bindLocal = Array.Empty<AnimationVector>();

        /// <summary>链根骨骼索引。</summary>
        public int RootBone;

        /// <summary>参与骨骼索引（含根）。</summary>
        public int[] BoneIndices = Array.Empty<int>();

        /// <summary>参数。</summary>
        public DynamicBoneParams Params = new DynamicBoneParams();

        /// <summary>关节数。</summary>
        public int JointCount => _positions.Length;

        /// <summary>
        /// 以初始世界位置初始化链。
        /// </summary>
        public void Initialize(AnimationVector[] worldPositions)
        {
            int count = worldPositions?.Length ?? 0;
            _positions = new AnimationVector[count];
            _previous = new AnimationVector[count];
            _lengths = new double[Math.Max(0, count - 1)];
            _bindLocal = new AnimationVector[count];

            for (int i = 0; i < count; i++)
            {
                _positions[i] = worldPositions[i];
                _previous[i] = worldPositions[i];
                if (i > 0)
                {
                    _lengths[i - 1] = AnimationVector.Distance(worldPositions[i - 1], worldPositions[i]);
                    _bindLocal[i] = worldPositions[i] - worldPositions[i - 1];
                }
            }
        }

        /// <summary>
        /// 步进一帧。
        /// </summary>
        /// <param name="deltaTime">帧间隔。</param>
        /// <param name="rootPosition">根关节当前世界位置（由动画驱动）。</param>
        /// <param name="colliders">碰撞体集合（可为 <c>null</c>）。</param>
        public void Step(double deltaTime, AnimationVector rootPosition, IReadOnlyList<IDynamicBoneCollider> colliders)
        {
            if (_positions.Length == 0)
            {
                return;
            }

            double dt = Math.Min(deltaTime, Params.MaxDeltaTime);
            if (dt <= 0d)
            {
                return;
            }

            _positions[0] = rootPosition;
            _previous[0] = rootPosition;

            AnimationVector acceleration = Params.Gravity + Params.Wind;
            double damping = Math.Max(0d, Math.Min(1d, 1d - Params.Damping));

            for (int i = 1; i < _positions.Length; i++)
            {
                AnimationVector current = _positions[i];
                AnimationVector velocity = (current - _previous[i]) * damping;
                AnimationVector next = current + velocity + acceleration * (dt * dt);

                // 刚度：向绑定相对方向回正
                AnimationVector rest = _positions[i - 1] + _bindLocal[i];
                next = AnimationVector.Lerp(next, rest, Math.Max(0d, Math.Min(1d, Params.Stiffness)));

                _previous[i] = current;
                _positions[i] = next;
            }

            // 长度约束 + 碰撞 + 角度限制，迭代两次
            for (int iteration = 0; iteration < 2; iteration++)
            {
                for (int i = 1; i < _positions.Length; i++)
                {
                    AnimationVector parent = _positions[i - 1];
                    AnimationVector delta = _positions[i] - parent;
                    double length = delta.Magnitude;
                    if (length > 1e-9d)
                    {
                        _positions[i] = parent + delta * (_lengths[i - 1] / length);
                    }

                    if (colliders != null)
                    {
                        for (int c = 0; c < colliders.Count; c++)
                        {
                            AnimationVector position = _positions[i];
                            colliders[c].Resolve(ref position, 0d);
                            _positions[i] = position;
                        }
                    }
                }
            }

            ApplyAngleLimit();
        }

        /// <summary>读取关节世界位置。</summary>
        public AnimationVector GetPosition(int joint)
        {
            return joint >= 0 && joint < _positions.Length ? _positions[joint] : AnimationVector.Zero;
        }

        private void ApplyAngleLimit()
        {
            double maxAngle = Params.MaxAngle;
            if (maxAngle <= 0d || maxAngle >= Math.PI)
            {
                return;
            }

            double cosLimit = Math.Cos(maxAngle);
            for (int i = 1; i < _positions.Length - 1; i++)
            {
                AnimationVector a = (_positions[i] - _positions[i - 1]).Normalized;
                AnimationVector b = (_positions[i + 1] - _positions[i]).Normalized;
                double dot = Math.Max(-1d, Math.Min(1d, AnimationVector.Dot(a, b)));
                if (dot >= cosLimit)
                {
                    continue;
                }

                // 超出限制时，把下一关节拉回锥体内（简化处理）
                AnimationVector dir = a * cosLimit + (b - a * dot).Normalized * Math.Sqrt(Math.Max(0d, 1d - cosLimit * cosLimit));
                _positions[i + 1] = _positions[i] + dir.Normalized * _lengths[i];
            }
        }
    }
}
