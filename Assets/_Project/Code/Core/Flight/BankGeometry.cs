using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The one home of the bank-angle geometry (M5 brief §C, UX §9.2): about the unit air-relative velocity v̂, lift-up û is the
    /// local vertical r̂'s component across v̂, right is v̂ × û; the lift direction at bank σ is cos σ·û + sin σ·(v̂ × û) — 0 lift up,
    /// +90° right, 180° lift down. Pure formulas.
    /// </summary>
    public static class BankGeometry
    {
        /// <summary>The lift direction (unit, BCI) at bank <paramref name="bank"/> for a vehicle at <paramref name="position"/> (BCI) moving along <paramref name="velocity"/> (unit, air-relative).</summary>
        public static Vector3d LiftDirection(Vector3d position, Vector3d velocity, double bank)
        {
            Vector3d up = LiftUp(position, velocity);
            return up * System.Math.Cos(bank) + Vector3d.Cross(velocity, up) * System.Math.Sin(bank);
        }

        /// <summary>The bank of lift direction <paramref name="lift"/> (any length, across <paramref name="velocity"/>), rad in (−π, π]; NaN when it has none.</summary>
        public static double BankOf(Vector3d position, Vector3d velocity, Vector3d lift) =>
            lift.SqrMagnitude > 0 ? SignedAngle(LiftUp(position, velocity), lift, velocity) : double.NaN;

        /// <summary>Lift-up: the local vertical's unit component across <paramref name="velocity"/> (any perpendicular when vertical).</summary>
        public static Vector3d LiftUp(Vector3d position, Vector3d velocity)
        {
            Vector3d r = position.Normalized;
            Vector3d up = r - velocity * Vector3d.Dot(r, velocity);
            if (up.SqrMagnitude > 1e-18)
            {
                return up.Normalized;
            }

            Vector3d any = System.Math.Abs(velocity.X) < 0.9 ? Vector3d.UnitX : Vector3d.UnitY;
            return (any - velocity * Vector3d.Dot(any, velocity)).Normalized;
        }

        /// <summary>The signed angle from <paramref name="from"/> to <paramref name="to"/> about the unit <paramref name="axis"/> (right-handed), rad in (−π, π].</summary>
        public static double SignedAngle(Vector3d from, Vector3d to, Vector3d axis) =>
            System.Math.Atan2(Vector3d.Dot(axis, Vector3d.Cross(from, to)), Vector3d.Dot(from, to) - Vector3d.Dot(from, axis) * Vector3d.Dot(to, axis));
    }
}
