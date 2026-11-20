using System;

namespace Spatium.Core.Math
{
    /// <summary>
    /// A double-precision 3-vector. Core's axes are right-handed (rules §11.1); the Unity scene's left-handed
    /// float space is reached only through the scene-space mapper on the engine side.
    /// </summary>
    public readonly struct Vector3d : IEquatable<Vector3d>
    {
        public readonly double X;
        public readonly double Y;
        public readonly double Z;

        public Vector3d(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static Vector3d Zero => new Vector3d(0, 0, 0);
        public static Vector3d UnitX => new Vector3d(1, 0, 0);
        public static Vector3d UnitY => new Vector3d(0, 1, 0);
        public static Vector3d UnitZ => new Vector3d(0, 0, 1);

        public double SqrMagnitude => X * X + Y * Y + Z * Z;
        public double Magnitude => System.Math.Sqrt(SqrMagnitude);

        /// <summary>The unit vector, or <see cref="Zero"/> for a zero-length vector.</summary>
        public Vector3d Normalized
        {
            get
            {
                double m = Magnitude;
                return m > 0 ? new Vector3d(X / m, Y / m, Z / m) : Zero;
            }
        }

        public static Vector3d operator +(Vector3d a, Vector3d b) => new Vector3d(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vector3d operator -(Vector3d a, Vector3d b) => new Vector3d(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vector3d operator -(Vector3d a) => new Vector3d(-a.X, -a.Y, -a.Z);
        public static Vector3d operator *(Vector3d a, double s) => new Vector3d(a.X * s, a.Y * s, a.Z * s);
        public static Vector3d operator *(double s, Vector3d a) => new Vector3d(a.X * s, a.Y * s, a.Z * s);
        public static Vector3d operator /(Vector3d a, double s) => new Vector3d(a.X / s, a.Y / s, a.Z / s);

        public static double Dot(Vector3d a, Vector3d b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        /// <summary>Right-handed cross product.</summary>
        public static Vector3d Cross(Vector3d a, Vector3d b) =>
            new Vector3d(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        public static double Distance(Vector3d a, Vector3d b) => (a - b).Magnitude;

        public static Vector3d Lerp(Vector3d a, Vector3d b, double t) => a + (b - a) * t;

        /// <summary>The angle between two vectors in radians, in [0, π]; 0 if either is zero.</summary>
        public static double Angle(Vector3d a, Vector3d b)
        {
            double denominator = System.Math.Sqrt(a.SqrMagnitude * b.SqrMagnitude);
            if (denominator <= 0)
            {
                return 0;
            }

            // atan2 of |a×b| and a·b stays accurate near 0 and π, where acos loses precision.
            return System.Math.Atan2(Cross(a, b).Magnitude, Dot(a, b));
        }

        /// <summary>The component of <paramref name="a"/> perpendicular to the unit vector <paramref name="unitNormal"/>.</summary>
        public static Vector3d ProjectOnPlane(Vector3d a, Vector3d unitNormal) => a - unitNormal * Dot(a, unitNormal);

        public bool Equals(Vector3d other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);
        public override bool Equals(object obj) => obj is Vector3d other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y, Z);
        public static bool operator ==(Vector3d a, Vector3d b) => a.Equals(b);
        public static bool operator !=(Vector3d a, Vector3d b) => !a.Equals(b);
        public override string ToString() => $"({X:R}, {Y:R}, {Z:R})";
    }
}
