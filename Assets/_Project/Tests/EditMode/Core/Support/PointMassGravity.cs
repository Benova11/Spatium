using Spatium.Core.Bodies;
using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// Test double: one point mass of parameter μ at the origin of every frame (μ = 0 is free space). Coast integrates
    /// numerically by RK4 in sub-steps of at most <see cref="CoastSubStep"/> s; there are no reference changes.
    /// </summary>
    public sealed class PointMassGravity : IGravityModel
    {
        const double CoastSubStep = 0.5;

        public PointMassGravity(double mu)
        {
            Mu = mu;
        }

        public double Mu { get; }

        public Vector3d AccelerationAt(BodyId referenceBody, Vector3d position, double time)
        {
            double r2 = position.SqrMagnitude;
            if (Mu == 0 || r2 == 0)
            {
                return Vector3d.Zero;
            }

            double r = System.Math.Sqrt(r2);
            return position * (-Mu / (r2 * r));
        }

        public StateVector Coast(BodyId referenceBody, StateVector state, double time, double dt)
        {
            int n = (int)System.Math.Ceiling(System.Math.Abs(dt) / CoastSubStep);
            if (n == 0)
            {
                return state;
            }

            double h = dt / n;
            Vector3d r = state.Position;
            Vector3d v = state.Velocity;
            for (int i = 0; i < n; i++)
            {
                double t = time + i * h;
                Vector3d a1 = AccelerationAt(referenceBody, r, t);
                Vector3d r2 = r + v * (0.5 * h), v2 = v + a1 * (0.5 * h);
                Vector3d a2 = AccelerationAt(referenceBody, r2, t + 0.5 * h);
                Vector3d r3 = r + v2 * (0.5 * h), v3 = v + a2 * (0.5 * h);
                Vector3d a3 = AccelerationAt(referenceBody, r3, t + 0.5 * h);
                Vector3d v4 = v + a3 * h;
                Vector3d a4 = AccelerationAt(referenceBody, r + v3 * h, t + h);
                r = r + (v + (v2 + v3) * 2.0 + v4) * (h / 6.0);
                v = v + (a1 + (a2 + a3) * 2.0 + a4) * (h / 6.0);
            }

            return new StateVector(r, v);
        }

        public bool TryFindReferenceChange(BodyId referenceBody, StateVector state, double time, double horizon, out ReferenceChange change)
        {
            change = default;
            return false;
        }
    }
}
