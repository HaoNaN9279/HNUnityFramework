using System;

namespace HN.Framework.Core.Level.Logic.Animation
{
    /// <summary>
    /// 逻辑层动画使用的最小三维向量。
    /// </summary>
    /// <remarks>
    /// 逻辑层的基准时基 <see cref="Driver.Common.HNLogicTime"/> 本身使用 <see cref="double"/>，
    /// 因此动画逻辑层统一使用 double 保证与既有逻辑模块（移动/AI/物理）一致的时间基准与确定性；
    /// 与表现层的 float 转换仅发生在 <c>AnimationRepresentation</c> 边界。
    /// </remarks>
    [Serializable]
    public struct AnimationVector : IEquatable<AnimationVector>
    {
        /// <summary>X 分量。</summary>
        public double X;

        /// <summary>Y 分量。</summary>
        public double Y;

        /// <summary>Z 分量。</summary>
        public double Z;

        /// <summary>零向量。</summary>
        public static AnimationVector Zero => default;

        /// <summary>单位向量 (1,1,1)。</summary>
        public static AnimationVector One => new AnimationVector(1d, 1d, 1d);

        /// <summary>单位上方向。</summary>
        public static AnimationVector Up => new AnimationVector(0d, 1d, 0d);

        /// <summary>单位前方向。</summary>
        public static AnimationVector Forward => new AnimationVector(0d, 0d, 1d);

        /// <summary>
        /// 构造向量。
        /// </summary>
        public AnimationVector(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>模长。</summary>
        public double Magnitude => Math.Sqrt(X * X + Y * Y + Z * Z);

        /// <summary>模长平方。</summary>
        public double SqrMagnitude => X * X + Y * Y + Z * Z;

        /// <summary>水平（XZ 平面）模长。</summary>
        public double PlanarMagnitude => Math.Sqrt(X * X + Z * Z);

        /// <summary>水平（XZ 平面）分量。</summary>
        public AnimationVector Planar => new AnimationVector(X, 0d, Z);

        /// <summary>是否零向量。</summary>
        public bool IsZero => X == 0d && Y == 0d && Z == 0d;

        /// <summary>
        /// 归一化向量；零向量返回零向量。
        /// </summary>
        public AnimationVector Normalized
        {
            get
            {
                double magnitude = Magnitude;
                return magnitude > 1e-9d ? new AnimationVector(X / magnitude, Y / magnitude, Z / magnitude) : Zero;
            }
        }

        /// <summary>点积。</summary>
        public static double Dot(AnimationVector a, AnimationVector b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        /// <summary>叉积。</summary>
        public static AnimationVector Cross(AnimationVector a, AnimationVector b)
        {
            return new AnimationVector(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X);
        }

        /// <summary>线性插值。</summary>
        public static AnimationVector Lerp(AnimationVector a, AnimationVector b, double t)
        {
            return new AnimationVector(
                a.X + (b.X - a.X) * t,
                a.Y + (b.Y - a.Y) * t,
                a.Z + (b.Z - a.Z) * t);
        }

        /// <summary>距离。</summary>
        public static double Distance(AnimationVector a, AnimationVector b) => (a - b).Magnitude;

        /// <summary>XZ 平面上的偏航角（弧度，0 指向 +Z）。</summary>
        public double PlanarYaw => Math.Atan2(X, Z);

        /// <summary>由偏航角（弧度）构造水平方向向量。</summary>
        public static AnimationVector FromYaw(double yawRadians)
        {
            return new AnimationVector(Math.Sin(yawRadians), 0d, Math.Cos(yawRadians));
        }

        /// <inheritdoc />
        public bool Equals(AnimationVector other) => X == other.X && Y == other.Y && Z == other.Z;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is AnimationVector other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = X.GetHashCode();
                hash = (hash * 397) ^ Y.GetHashCode();
                hash = (hash * 397) ^ Z.GetHashCode();
                return hash;
            }
        }

        /// <inheritdoc />
        public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";

        /// <summary>向量加法。</summary>
        public static AnimationVector operator +(AnimationVector a, AnimationVector b) => new AnimationVector(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        /// <summary>向量减法。</summary>
        public static AnimationVector operator -(AnimationVector a, AnimationVector b) => new AnimationVector(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        /// <summary>向量取负。</summary>
        public static AnimationVector operator -(AnimationVector a) => new AnimationVector(-a.X, -a.Y, -a.Z);

        /// <summary>向量乘标量。</summary>
        public static AnimationVector operator *(AnimationVector a, double scalar) => new AnimationVector(a.X * scalar, a.Y * scalar, a.Z * scalar);

        /// <summary>标量乘向量。</summary>
        public static AnimationVector operator *(double scalar, AnimationVector a) => a * scalar;

        /// <summary>向量除标量。</summary>
        public static AnimationVector operator /(AnimationVector a, double scalar)
        {
            if (Math.Abs(scalar) < 1e-9d)
            {
                return Zero;
            }

            return new AnimationVector(a.X / scalar, a.Y / scalar, a.Z / scalar);
        }

        /// <summary>向量相等。</summary>
        public static bool operator ==(AnimationVector a, AnimationVector b) => a.Equals(b);

        /// <summary>向量不等。</summary>
        public static bool operator !=(AnimationVector a, AnimationVector b) => !a.Equals(b);
    }
}
