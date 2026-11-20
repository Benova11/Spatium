using System;

namespace Spatium.Core.Math
{
    /// <summary>Eigen-decomposition of symmetric 3×3 matrices by cyclic Jacobi rotations (pure, allocation-free).</summary>
    public static class SymmetricEigen
    {
        const int MaxSweeps = 32;

        /// <summary>
        /// The Moore–Penrose pseudo-inverse of the symmetric matrix <paramref name="m"/>: eigenvalues at or below
        /// <paramref name="relativeTolerance"/> × the largest |eigenvalue| are treated as 0 (their directions dropped).
        /// </summary>
        public static Matrix3d PseudoInverse(Matrix3d m, double relativeTolerance)
        {
            Decompose(m, out Vector3d values, out Matrix3d vectors);
            double largest = System.Math.Max(System.Math.Abs(values.X), System.Math.Max(System.Math.Abs(values.Y), System.Math.Abs(values.Z)));
            if (!(largest > 0))
            {
                return Matrix3d.Zero;
            }

            double cut = relativeTolerance * largest;
            Matrix3d inverseValues = Matrix3d.Diagonal(Invert(values.X, cut), Invert(values.Y, cut), Invert(values.Z, cut));
            return vectors * inverseValues * vectors.Transpose;
        }

        /// <summary>
        /// <paramref name="m"/> = V·diag(<paramref name="values"/>)·Vᵀ with V = <paramref name="vectors"/> orthonormal (its
        /// columns are the eigenvectors). Only the symmetric part of <paramref name="m"/> is read.
        /// </summary>
        public static void Decompose(Matrix3d m, out Vector3d values, out Matrix3d vectors)
        {
            Span<double> a = stackalloc double[9];
            Span<double> v = stackalloc double[9];
            a[0] = m.M00;
            a[4] = m.M11;
            a[8] = m.M22;
            a[1] = a[3] = 0.5 * (m.M01 + m.M10);
            a[2] = a[6] = 0.5 * (m.M02 + m.M20);
            a[5] = a[7] = 0.5 * (m.M12 + m.M21);
            v[0] = v[4] = v[8] = 1;

            for (int sweep = 0; sweep < MaxSweeps; sweep++)
            {
                double off = a[1] * a[1] + a[2] * a[2] + a[5] * a[5];
                double scale = a[0] * a[0] + a[4] * a[4] + a[8] * a[8] + 2 * off;
                if (off == 0 || off <= 1e-32 * scale)
                {
                    break;
                }

                Rotate(a, v, 0, 1);
                Rotate(a, v, 0, 2);
                Rotate(a, v, 1, 2);
            }

            values = new Vector3d(a[0], a[4], a[8]);
            vectors = new Matrix3d(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8]);
        }

        static double Invert(double value, double cut) => System.Math.Abs(value) > cut ? 1 / value : 0;

        /// <summary>
        /// One Jacobi rotation zeroing a[p, q] (row-major 3×3): A ← JᵀAJ, V ← VJ, with J the plane rotation in (p, q)
        /// (Numerical Recipes §11.1 convention).
        /// </summary>
        static void Rotate(Span<double> a, Span<double> v, int p, int q)
        {
            double apq = a[p * 3 + q];
            if (apq == 0)
            {
                return;
            }

            double theta = (a[q * 3 + q] - a[p * 3 + p]) / (2 * apq);
            double t = (theta >= 0 ? 1.0 : -1.0) / (System.Math.Abs(theta) + System.Math.Sqrt(theta * theta + 1));
            double c = 1 / System.Math.Sqrt(t * t + 1);
            double s = t * c;

            for (int k = 0; k < 3; k++)
            {
                double akp = a[k * 3 + p], akq = a[k * 3 + q];
                a[k * 3 + p] = c * akp - s * akq;
                a[k * 3 + q] = s * akp + c * akq;
            }

            for (int k = 0; k < 3; k++)
            {
                double apk = a[p * 3 + k], aqk = a[q * 3 + k];
                a[p * 3 + k] = c * apk - s * aqk;
                a[q * 3 + k] = s * apk + c * aqk;
            }

            for (int k = 0; k < 3; k++)
            {
                double vkp = v[k * 3 + p], vkq = v[k * 3 + q];
                v[k * 3 + p] = c * vkp - s * vkq;
                v[k * 3 + q] = s * vkp + c * vkq;
            }
        }
    }
}
