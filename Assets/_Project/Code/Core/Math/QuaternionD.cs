using System;

namespace Spatium.Core.Math
{
    /// <summary>
    /// A double-precision rotation (unit quaternion, Hamilton convention, right-handed).
    /// <c>q.Rotate(v)</c> rotates <c>v</c>; <c>a * b</c> applies <c>b</c> first, then <c>a</c>.
    /// </summary>
    public readonly struct QuaternionD : IEquatable<QuaternionD>
    {
        public readonly double X;
        public readonly double Y;
        public readonly double Z;
        public readonly double W;

        public QuaternionD(double x, double y, double z, double w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        public static QuaternionD Identity => new QuaternionD(0, 0, 0, 1);

        public double SqrMagnitude => X * X + Y * Y + Z * Z + W * W;

        /// <summary>The unit quaternion; identity if the length is zero.</summary>
        public QuaternionD Normalized
        {
            get
            {
                double m = System.Math.Sqrt(SqrMagnitude);
                return m > 0 ? new QuaternionD(X / m, Y / m, Z / m, W / m) : Identity;
            }
        }

        /// <summary>The inverse rotation (the conjugate — valid for unit quaternions).</summary>
        public QuaternionD Inverse => new QuaternionD(-X, -Y, -Z, W);

        public static QuaternionD operator *(QuaternionD a, QuaternionD b) => new QuaternionD(
            a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
            a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
            a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
            a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

        public Vector3d Rotate(Vector3d v)
        {
            // v' = v + 2w(u×v) + 2u×(u×v), with u the vector part.
            var u = new Vector3d(X, Y, Z);
            Vector3d uv = Vector3d.Cross(u, v);
            Vector3d uuv = Vector3d.Cross(u, uv);
            return v + (uv * W + uuv) * 2.0;
        }

        /// <summary>A right-handed rotation of <paramref name="angle"/> radians about <paramref name="axis"/>.</summary>
        public static QuaternionD AxisAngle(Vector3d axis, double angle)
        {
            Vector3d n = axis.Normalized;
            double half = 0.5 * angle;
            double s = System.Math.Sin(half);
            return new QuaternionD(n.X * s, n.Y * s, n.Z * s, System.Math.Cos(half));
        }

        /// <summary>The rotation as a rotation vector: axis times angle (radians), angle in [0, π].</summary>
        public Vector3d ToRotationVector()
        {
            QuaternionD q = W < 0 ? new QuaternionD(-X, -Y, -Z, -W) : this;
            var u = new Vector3d(q.X, q.Y, q.Z);
            double sinHalf = u.Magnitude;
            if (sinHalf < 1e-15)
            {
                return u * 2.0;
            }

            double angle = 2.0 * System.Math.Atan2(sinHalf, q.W);
            return u * (angle / sinHalf);
        }

        /// <summary>The rotation for a rotation vector (axis times angle, radians).</summary>
        public static QuaternionD FromRotationVector(Vector3d rotationVector)
        {
            double angle = rotationVector.Magnitude;
            return angle < 1e-15
                ? new QuaternionD(0.5 * rotationVector.X, 0.5 * rotationVector.Y, 0.5 * rotationVector.Z, 1).Normalized
                : AxisAngle(rotationVector, angle);
        }

        /// <summary>The shortest rotation taking direction <paramref name="from"/> to direction <paramref name="to"/>.</summary>
        public static QuaternionD FromTo(Vector3d from, Vector3d to)
        {
            Vector3d f = from.Normalized;
            Vector3d t = to.Normalized;
            double d = Vector3d.Dot(f, t);
            if (d < -1 + 1e-12)
            {
                // Opposite: any axis perpendicular to f.
                Vector3d axis = Vector3d.Cross(System.Math.Abs(f.X) < 0.9 ? Vector3d.UnitX : Vector3d.UnitY, f);
                return AxisAngle(axis, System.Math.PI);
            }

            Vector3d c = Vector3d.Cross(f, t);
            return new QuaternionD(c.X, c.Y, c.Z, 1 + d).Normalized;
        }

        /// <summary>
        /// The rotation whose local +Z points along <paramref name="forward"/> and whose local +Y is as close
        /// to <paramref name="up"/> as that allows (local +X = up × forward, right-handed).
        /// </summary>
        public static QuaternionD LookRotation(Vector3d forward, Vector3d up)
        {
            Vector3d z = forward.Normalized;
            Vector3d x = Vector3d.Cross(up, z).Normalized;
            if (x.SqrMagnitude < 1e-24)
            {
                x = Vector3d.Cross(System.Math.Abs(z.X) < 0.9 ? Vector3d.UnitX : Vector3d.UnitY, z).Normalized;
            }

            Vector3d y = Vector3d.Cross(z, x);
            return FromBasis(x, y, z);
        }

        /// <summary>The rotation whose local X, Y, Z axes are the given orthonormal, right-handed vectors.</summary>
        public static QuaternionD FromBasis(Vector3d x, Vector3d y, Vector3d z)
        {
            double trace = x.X + y.Y + z.Z;
            QuaternionD q;
            if (trace > 0)
            {
                double s = System.Math.Sqrt(trace + 1.0) * 2;
                q = new QuaternionD((y.Z - z.Y) / s, (z.X - x.Z) / s, (x.Y - y.X) / s, 0.25 * s);
            }
            else if (x.X > y.Y && x.X > z.Z)
            {
                double s = System.Math.Sqrt(1.0 + x.X - y.Y - z.Z) * 2;
                q = new QuaternionD(0.25 * s, (y.X + x.Y) / s, (z.X + x.Z) / s, (y.Z - z.Y) / s);
            }
            else if (y.Y > z.Z)
            {
                double s = System.Math.Sqrt(1.0 + y.Y - x.X - z.Z) * 2;
                q = new QuaternionD((y.X + x.Y) / s, 0.25 * s, (z.Y + y.Z) / s, (z.X - x.Z) / s);
            }
            else
            {
                double s = System.Math.Sqrt(1.0 + z.Z - x.X - y.Y) * 2;
                q = new QuaternionD((z.X + x.Z) / s, (z.Y + y.Z) / s, 0.25 * s, (x.Y - y.X) / s);
            }

            return q.Normalized;
        }

        public static QuaternionD Slerp(QuaternionD a, QuaternionD b, double t)
        {
            double dot = a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W;
            if (dot < 0)
            {
                b = new QuaternionD(-b.X, -b.Y, -b.Z, -b.W);
                dot = -dot;
            }

            if (dot > 0.9999999)
            {
                return new QuaternionD(
                    a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t, a.W + (b.W - a.W) * t).Normalized;
            }

            double theta = System.Math.Acos(dot);
            double sin = System.Math.Sin(theta);
            double wa = System.Math.Sin((1 - t) * theta) / sin;
            double wb = System.Math.Sin(t * theta) / sin;
            return new QuaternionD(a.X * wa + b.X * wb, a.Y * wa + b.Y * wb, a.Z * wa + b.Z * wb, a.W * wa + b.W * wb);
        }

        public bool Equals(QuaternionD other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z) && W.Equals(other.W);
        public override bool Equals(object obj) => obj is QuaternionD other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y, Z, W);
        public static bool operator ==(QuaternionD a, QuaternionD b) => a.Equals(b);
        public static bool operator !=(QuaternionD a, QuaternionD b) => !a.Equals(b);
        public override string ToString() => $"({X:R}, {Y:R}, {Z:R}, {W:R})";
    }
}
