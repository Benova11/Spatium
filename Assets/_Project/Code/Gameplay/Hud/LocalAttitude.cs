using Spatium.Core.Math;

namespace Spatium.Gameplay.Hud
{
    /// <summary>Heading, pitch and roll of a vehicle against its local horizon frame, radians.</summary>
    public readonly struct AttitudeAngles
    {
        public AttitudeAngles(double heading, double pitch, double roll)
        {
            Heading = heading;
            Pitch = pitch;
            Roll = roll;
        }

        /// <summary>Azimuth of the nose from north towards east, [0, 2π).</summary>
        public double Heading { get; }

        /// <summary>Elevation of the nose above the local horizon, [−π/2, π/2].</summary>
        public double Pitch { get; }

        /// <summary>Rotation about the nose, positive when the vehicle's top leans right, [−π, π).</summary>
        public double Roll { get; }
    }

    /// <summary>
    /// The aviation angles of a vehicle (nose = vehicle +Z, top = vehicle +Y; Core's right-handed axes) in a local
    /// east-north-up frame. Pure geometry; the frame itself comes from the body (up = radial, north from the spin axis).
    /// </summary>
    public static class LocalAttitude
    {
        /// <summary>The east, north and up unit vectors at <paramref name="position"/> (BCI) for a body spinning about <paramref name="axis"/>.</summary>
        public static void Frame(Vector3d position, Vector3d axis, out Vector3d east, out Vector3d north, out Vector3d up)
        {
            up = position.Normalized;
            north = Vector3d.ProjectOnPlane(axis, up).Normalized;
            if (north.SqrMagnitude < 0.5)
            {
                // Over a pole north is undefined: any horizontal direction will do.
                Vector3d helper = System.Math.Abs(up.X) < 0.9 ? Vector3d.UnitX : Vector3d.UnitY;
                north = Vector3d.ProjectOnPlane(helper, up).Normalized;
            }

            east = Vector3d.Cross(north, up);
        }

        /// <summary>Heading, pitch and roll of <paramref name="attitude"/> (vehicle → inertial) in the given local frame.</summary>
        public static AttitudeAngles Angles(QuaternionD attitude, Vector3d east, Vector3d north, Vector3d up)
        {
            Vector3d nose = attitude.Rotate(Vector3d.UnitZ);
            Vector3d top = attitude.Rotate(Vector3d.UnitY);
            double e = Vector3d.Dot(nose, east);
            double n = Vector3d.Dot(nose, north);
            double u = MathD.Clamp(Vector3d.Dot(nose, up), -1.0, 1.0);
            double pitch = System.Math.Asin(u);

            double horizontal = System.Math.Sqrt(e * e + n * n);
            if (horizontal < 1e-9)
            {
                // Nose straight up or down: heading is where the vehicle's belly faces, roll folds into it.
                Vector3d belly = -top;
                double heading0 = MathD.WrapTwoPi(System.Math.Atan2(Vector3d.Dot(belly, east), Vector3d.Dot(belly, north)) + (u > 0 ? 0 : System.Math.PI));
                return new AttitudeAngles(heading0, pitch, 0);
            }

            double heading = MathD.WrapTwoPi(System.Math.Atan2(e, n));
            Vector3d level = (east * e + north * n) / horizontal;
            // The top the vehicle would have at zero roll: perpendicular to the nose, leaning towards up.
            Vector3d topAtZeroRoll = up * System.Math.Cos(pitch) - level * System.Math.Sin(pitch);
            double roll = System.Math.Atan2(Vector3d.Dot(nose, Vector3d.Cross(topAtZeroRoll, top)), Vector3d.Dot(topAtZeroRoll, top));
            return new AttitudeAngles(heading, pitch, MathD.WrapPi(roll));
        }
    }
}
