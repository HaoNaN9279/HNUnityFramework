using System;

namespace HN.Framework.Core.Level.Logic.Animation.Additive
{
    /// <summary>
    /// 逻辑层四元数（double 精度）。仅用于 Additive 混合等姿态运算，不参与物理或渲染。
    /// </summary>
    public struct AnimationQuaternion : IEquatable<AnimationQuaternion>
    {
        /// <summary>X 分量。</summary>
        public double X;

        /// <summary>Y 分量。</summary>
        public double Y;

        /// <summary>Z 分量。</summary>
        public double Z;

        /// <summary>W 分量。</summary>
        public double W;

        /// <summary>单位四元数。</summary>
        public static AnimationQuaternion Identity
        {
            get { return new AnimationQuaternion(0d, 0d, 0d, 1d); }
        }

        /// <summary>
        /// 构造四元数。
        /// </summary>
        public AnimationQuaternion(double x, double y, double z, double w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        /// <summary>模长。</summary>
        public double Magnitude
        {
            get { return Math.Sqrt(X * X + Y * Y + Z * Z + W * W); }
        }

        /// <summary>共轭（单位四元数下即逆）。</summary>
        public AnimationQuaternion Conjugate
        {
            get { return new AnimationQuaternion(-X, -Y, -Z, W); }
        }

        /// <summary>归一化结果。</summary>
        public AnimationQuaternion Normalized
        {
            get
            {
                double length = Magnitude;
                if (length <= 0d)
                {
                    return Identity;
                }

                double inverse = 1d / length;
                return new AnimationQuaternion(X * inverse, Y * inverse, Z * inverse, W * inverse);
            }
        }

        /// <summary>
        /// 绕轴旋转构造四元数（右手系，角度为弧度）。
        /// </summary>
        public static AnimationQuaternion AngleAxis(double angleRadians, AnimationVector axis)
        {
            AnimationVector normalized = axis.Normalized;
            if (normalized.IsZero)
            {
                return Identity;
            }

            double half = angleRadians * 0.5d;
            double sin = Math.Sin(half);
            return new AnimationQuaternion(normalized.X * sin, normalized.Y * sin, normalized.Z * sin, Math.Cos(half));
        }

        /// <summary>
        /// 四元数乘法（组合旋转，先 <paramref name="b"/> 后 <paramref name="a"/>）。
        /// </summary>
        public static AnimationQuaternion Multiply(in AnimationQuaternion a, in AnimationQuaternion b)
        {
            return new AnimationQuaternion(
                a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
                a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
                a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
                a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);
        }

        /// <summary>
        /// 点积。
        /// </summary>
        public static double Dot(in AnimationQuaternion a, in AnimationQuaternion b)
        {
            return a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W;
        }

        /// <summary>
        /// 球面线性插值。输入不归一化时会先归一化。
        /// </summary>
        public static AnimationQuaternion Slerp(in AnimationQuaternion a, in AnimationQuaternion b, double t)
        {
            AnimationQuaternion from = a.Normalized;
            AnimationQuaternion to = b.Normalized;

            double dot = Dot(from, to);
            if (dot < 0d)
            {
                to = new AnimationQuaternion(-to.X, -to.Y, -to.Z, -to.W);
                dot = -dot;
            }

            if (dot > 0.9995d)
            {
                return LerpUnclamped(from, to, t).Normalized;
            }

            double theta = Math.Acos(dot);
            double sinTheta = Math.Sin(theta);
            if (Math.Abs(sinTheta) < 1e-12d)
            {
                return from;
            }

            double scaleFrom = Math.Sin((1d - t) * theta) / sinTheta;
            double scaleTo = Math.Sin(t * theta) / sinTheta;

            return new AnimationQuaternion(
                from.X * scaleFrom + to.X * scaleTo,
                from.Y * scaleFrom + to.Y * scaleTo,
                from.Z * scaleFrom + to.Z * scaleTo,
                from.W * scaleFrom + to.W * scaleTo);
        }

        /// <summary>
        /// 用四元数旋转向量。
        /// </summary>
        public static AnimationVector Rotate(in AnimationQuaternion rotation, AnimationVector vector)
        {
            AnimationQuaternion q = rotation.Normalized;
            var pure = new AnimationQuaternion(vector.X, vector.Y, vector.Z, 0d);
            AnimationQuaternion result = Multiply(Multiply(q, pure), q.Conjugate);
            return new AnimationVector(result.X, result.Y, result.Z);
        }

        private static AnimationQuaternion LerpUnclamped(in AnimationQuaternion a, in AnimationQuaternion b, double t)
        {
            return new AnimationQuaternion(
                a.X + (b.X - a.X) * t,
                a.Y + (b.Y - a.Y) * t,
                a.Z + (b.Z - a.Z) * t,
                a.W + (b.W - a.W) * t);
        }

        /// <inheritdoc />
        public bool Equals(AnimationQuaternion other)
        {
            return X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z) && W.Equals(other.W);
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return obj is AnimationQuaternion other && Equals(other);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = X.GetHashCode();
                hash = (hash * 397) ^ Y.GetHashCode();
                hash = (hash * 397) ^ Z.GetHashCode();
                hash = (hash * 397) ^ W.GetHashCode();
                return hash;
            }
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return "(" + X + ", " + Y + ", " + Z + ", " + W + ")";
        }
    }
}
