using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// The manoeuvre basis at a state — the one definition in Core. Prograde = v̂; Normal = ĥ = (r × v)/|r × v|
    /// (orbit normal); Radial = Prograde × Normal (in the orbit plane, perpendicular to the velocity, pointing
    /// away from the body on a circular orbit). (Prograde, Normal, Radial) is right-handed and orthonormal.
    /// </summary>
    public readonly struct ManoeuvreBasis
    {
        /// <summary>Unit vector along the velocity.</summary>
        public readonly Vector3d Prograde;

        /// <summary>Unit orbit normal (r × v).</summary>
        public readonly Vector3d Normal;

        /// <summary>Unit radial-out vector (Prograde × Normal).</summary>
        public readonly Vector3d Radial;

        ManoeuvreBasis(Vector3d prograde, Vector3d normal, Vector3d radial)
        {
            Prograde = prograde;
            Normal = normal;
            Radial = radial;
        }

        /// <summary>The basis at <paramref name="state"/>. A purely radial or zero velocity falls back to a basis built from the position.</summary>
        public static ManoeuvreBasis At(StateVector state)
        {
            Vector3d prograde = state.Velocity.Normalized;
            Vector3d normal = Vector3d.Cross(state.Position, state.Velocity).Normalized;
            if (prograde.SqrMagnitude == 0)
            {
                prograde = state.Position.Normalized;
            }

            if (normal.SqrMagnitude == 0)
            {
                Vector3d helper = System.Math.Abs(prograde.Z) < 0.9 ? Vector3d.UnitZ : Vector3d.UnitX;
                normal = Vector3d.Cross(helper, prograde).Normalized;
            }

            return new ManoeuvreBasis(prograde, normal, Vector3d.Cross(prograde, normal));
        }

        /// <summary>The inertial vector for components along (Prograde, Normal, Radial).</summary>
        public Vector3d ToInertial(double prograde, double normal, double radial) =>
            Prograde * prograde + Normal * normal + Radial * radial;
    }
}
