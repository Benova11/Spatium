using System;

namespace Spatium.Core.Math
{
    /// <summary>
    /// A double-precision 3×3 matrix, row-major (<c>Mrc</c> = row r, column c). Used for inertia tensors (symmetric)
    /// and rotation matrices. <c>m * v</c> treats <c>v</c> as a column vector.
    /// </summary>
    public readonly struct Matrix3d : IEquatable<Matrix3d>
    {
        public readonly double M00, M01, M02;
        public readonly double M10, M11, M12;
        public readonly double M20, M21, M22;

        public Matrix3d(
            double m00, double m01, double m02,
            double m10, double m11, double m12,
            double m20, double m21, double m22)
        {
            M00 = m00; M01 = m01; M02 = m02;
            M10 = m10; M11 = m11; M12 = m12;
            M20 = m20; M21 = m21; M22 = m22;
        }

        public static Matrix3d Zero => new Matrix3d(0, 0, 0, 0, 0, 0, 0, 0, 0);
        public static Matrix3d Identity => Diagonal(1, 1, 1);

        /// <summary>A diagonal matrix (e.g. principal moments of inertia).</summary>
        public static Matrix3d Diagonal(double xx, double yy, double zz) => new Matrix3d(xx, 0, 0, 0, yy, 0, 0, 0, zz);

        /// <summary>The rotation matrix of a unit quaternion (its columns are the rotated unit axes).</summary>
        public static Matrix3d FromRotation(QuaternionD q)
        {
            double xx = q.X * q.X, yy = q.Y * q.Y, zz = q.Z * q.Z;
            double xy = q.X * q.Y, xz = q.X * q.Z, yz = q.Y * q.Z;
            double wx = q.W * q.X, wy = q.W * q.Y, wz = q.W * q.Z;
            return new Matrix3d(
                1 - 2 * (yy + zz), 2 * (xy - wz), 2 * (xz + wy),
                2 * (xy + wz), 1 - 2 * (xx + zz), 2 * (yz - wx),
                2 * (xz - wy), 2 * (yz + wx), 1 - 2 * (xx + yy));
        }

        /// <summary>
        /// The parallel-axis term for a mass <paramref name="mass"/> whose centre is at <paramref name="offset"/> from
        /// the reference point: <c>m (|d|² E − d dᵀ)</c>. Added to a tensor about the mass's own centre it gives the
        /// tensor about the reference point.
        /// </summary>
        public static Matrix3d ParallelAxis(double mass, Vector3d offset)
        {
            double d2 = offset.SqrMagnitude;
            return new Matrix3d(
                mass * (d2 - offset.X * offset.X), -mass * offset.X * offset.Y, -mass * offset.X * offset.Z,
                -mass * offset.Y * offset.X, mass * (d2 - offset.Y * offset.Y), -mass * offset.Y * offset.Z,
                -mass * offset.Z * offset.X, -mass * offset.Z * offset.Y, mass * (d2 - offset.Z * offset.Z));
        }

        public Matrix3d Transpose => new Matrix3d(M00, M10, M20, M01, M11, M21, M02, M12, M22);

        public double Determinant =>
            M00 * (M11 * M22 - M12 * M21) - M01 * (M10 * M22 - M12 * M20) + M02 * (M10 * M21 - M11 * M20);

        /// <summary>The inverse; throws if the matrix is singular (a body with no mass has no inertia).</summary>
        public Matrix3d Inverse
        {
            get
            {
                double det = Determinant;
                if (det == 0 || double.IsNaN(det))
                {
                    throw new InvalidOperationException("Matrix3d is singular.");
                }

                double inv = 1.0 / det;
                return new Matrix3d(
                    (M11 * M22 - M12 * M21) * inv, (M02 * M21 - M01 * M22) * inv, (M01 * M12 - M02 * M11) * inv,
                    (M12 * M20 - M10 * M22) * inv, (M00 * M22 - M02 * M20) * inv, (M02 * M10 - M00 * M12) * inv,
                    (M10 * M21 - M11 * M20) * inv, (M01 * M20 - M00 * M21) * inv, (M00 * M11 - M01 * M10) * inv);
            }
        }

        /// <summary>
        /// This tensor expressed in a frame rotated by <paramref name="rotation"/>: <c>R I Rᵀ</c>. For a part's inertia
        /// about its own axes, pass the part → vehicle rotation to get it in the vehicle frame.
        /// </summary>
        public Matrix3d Rotated(QuaternionD rotation)
        {
            Matrix3d r = FromRotation(rotation);
            return r * this * r.Transpose;
        }

        public static Matrix3d operator +(Matrix3d a, Matrix3d b) => new Matrix3d(
            a.M00 + b.M00, a.M01 + b.M01, a.M02 + b.M02,
            a.M10 + b.M10, a.M11 + b.M11, a.M12 + b.M12,
            a.M20 + b.M20, a.M21 + b.M21, a.M22 + b.M22);

        public static Matrix3d operator -(Matrix3d a, Matrix3d b) => new Matrix3d(
            a.M00 - b.M00, a.M01 - b.M01, a.M02 - b.M02,
            a.M10 - b.M10, a.M11 - b.M11, a.M12 - b.M12,
            a.M20 - b.M20, a.M21 - b.M21, a.M22 - b.M22);

        public static Matrix3d operator *(Matrix3d a, double s) => new Matrix3d(
            a.M00 * s, a.M01 * s, a.M02 * s, a.M10 * s, a.M11 * s, a.M12 * s, a.M20 * s, a.M21 * s, a.M22 * s);

        public static Vector3d operator *(Matrix3d m, Vector3d v) => new Vector3d(
            m.M00 * v.X + m.M01 * v.Y + m.M02 * v.Z,
            m.M10 * v.X + m.M11 * v.Y + m.M12 * v.Z,
            m.M20 * v.X + m.M21 * v.Y + m.M22 * v.Z);

        public static Matrix3d operator *(Matrix3d a, Matrix3d b) => new Matrix3d(
            a.M00 * b.M00 + a.M01 * b.M10 + a.M02 * b.M20,
            a.M00 * b.M01 + a.M01 * b.M11 + a.M02 * b.M21,
            a.M00 * b.M02 + a.M01 * b.M12 + a.M02 * b.M22,
            a.M10 * b.M00 + a.M11 * b.M10 + a.M12 * b.M20,
            a.M10 * b.M01 + a.M11 * b.M11 + a.M12 * b.M21,
            a.M10 * b.M02 + a.M11 * b.M12 + a.M12 * b.M22,
            a.M20 * b.M00 + a.M21 * b.M10 + a.M22 * b.M20,
            a.M20 * b.M01 + a.M21 * b.M11 + a.M22 * b.M21,
            a.M20 * b.M02 + a.M21 * b.M12 + a.M22 * b.M22);

        public bool Equals(Matrix3d o) =>
            M00.Equals(o.M00) && M01.Equals(o.M01) && M02.Equals(o.M02) &&
            M10.Equals(o.M10) && M11.Equals(o.M11) && M12.Equals(o.M12) &&
            M20.Equals(o.M20) && M21.Equals(o.M21) && M22.Equals(o.M22);

        public override bool Equals(object obj) => obj is Matrix3d other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine(HashCode.Combine(M00, M01, M02, M10, M11), HashCode.Combine(M12, M20, M21, M22));

        public static bool operator ==(Matrix3d a, Matrix3d b) => a.Equals(b);
        public static bool operator !=(Matrix3d a, Matrix3d b) => !a.Equals(b);

        public override string ToString() =>
            $"[({M00:R}, {M01:R}, {M02:R}), ({M10:R}, {M11:R}, {M12:R}), ({M20:R}, {M21:R}, {M22:R})]";
    }
}
