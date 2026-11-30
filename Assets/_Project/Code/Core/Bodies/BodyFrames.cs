using System.Collections.Generic;
using Spatium.Core.Math;

namespace Spatium.Core.Bodies
{
    /// <summary>The reference <see cref="IBodyFrames"/>: spherical bodies spinning uniformly about a fixed axis.</summary>
    public sealed class BodyFrames : IBodyFrames
    {
        readonly IBodyCatalog _catalog;
        readonly Dictionary<BodyId, QuaternionD> _equatorAtZeroAngle = new Dictionary<BodyId, QuaternionD>();

        public BodyFrames(IBodyCatalog catalog)
        {
            _catalog = catalog;
            IReadOnlyList<CelestialBodyDefinition> bodies = catalog.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                _equatorAtZeroAngle.Add(bodies[i].Id, ZeroAngleOrientation(bodies[i].RotationAxis));
            }
        }

        public QuaternionD EquatorToInertial(BodyId body) => _equatorAtZeroAngle[body];

        public QuaternionD BodyFixedToInertial(BodyId body, double time)
        {
            CelestialBodyDefinition definition = _catalog.Get(body);
            double turns = time / definition.SiderealRotationPeriod;
            double angle = definition.RotationAngleAtEpoch + MathD.TwoPi * (turns - System.Math.Floor(turns));
            return _equatorAtZeroAngle[body] * QuaternionD.AxisAngle(Vector3d.UnitZ, angle);
        }

        public Orbits.StateVector CarriedWithRotation(BodyId body, Orbits.StateVector state, double fromTime, double toTime)
        {
            QuaternionD turn = BodyFixedToInertial(body, toTime) * BodyFixedToInertial(body, fromTime).Inverse;
            return new Orbits.StateVector(turn.Rotate(state.Position), turn.Rotate(state.Velocity));
        }

        public Vector3d SurfacePosition(BodyId body, GeodeticCoordinate where, double time) =>
            BodyFixedToInertial(body, time).Rotate(BodyFixed(_catalog.Get(body).Radius, where));

        public void SurfacePositions(BodyId body, IReadOnlyList<GeodeticCoordinate> where, double time, Vector3d[] positions)
        {
            int count = where.Count;
            if (positions == null || positions.Length < count)
            {
                throw new System.ArgumentException("The buffer is shorter than the list of coordinates.", nameof(positions));
            }

            double radius = _catalog.Get(body).Radius;
            QuaternionD toInertial = BodyFixedToInertial(body, time);
            for (int i = 0; i < count; i++)
            {
                positions[i] = toInertial.Rotate(BodyFixed(radius, where[i]));
            }
        }

        /// <summary>A geodetic coordinate's position in the body-fixed axes (a sphere of <paramref name="bodyRadius"/>).</summary>
        static Vector3d BodyFixed(double bodyRadius, GeodeticCoordinate where)
        {
            double radius = bodyRadius + where.Altitude;
            double cosLat = System.Math.Cos(where.Latitude);
            return new Vector3d(
                radius * cosLat * System.Math.Cos(where.Longitude),
                radius * cosLat * System.Math.Sin(where.Longitude),
                radius * System.Math.Sin(where.Latitude));
        }

        public GeodeticCoordinate ToGeodetic(BodyId body, Vector3d bciPosition, double time)
        {
            Vector3d local = BodyFixedToInertial(body, time).Inverse.Rotate(bciPosition);
            double horizontal = System.Math.Sqrt(local.X * local.X + local.Y * local.Y);
            double latitude = System.Math.Atan2(local.Z, horizontal);
            double longitude = MathD.WrapPi(System.Math.Atan2(local.Y, local.X));
            return new GeodeticCoordinate(latitude, longitude, local.Magnitude - _catalog.Get(body).Radius);
        }

        public Vector3d RotationVelocityAt(BodyId body, Vector3d bciPosition) => Vector3d.Cross(AngularVelocity(body), bciPosition);

        public Vector3d AngularVelocity(BodyId body)
        {
            CelestialBodyDefinition definition = _catalog.Get(body);
            return definition.RotationAxis * (MathD.TwoPi / definition.SiderealRotationPeriod);
        }

        public QuaternionD LocalFrameToInertial(BodyId body, GeodeticCoordinate where, double time)
        {
            double sinLat = System.Math.Sin(where.Latitude), cosLat = System.Math.Cos(where.Latitude);
            double sinLon = System.Math.Sin(where.Longitude), cosLon = System.Math.Cos(where.Longitude);
            var east = new Vector3d(-sinLon, cosLon, 0);
            var north = new Vector3d(-sinLat * cosLon, -sinLat * sinLon, cosLat);
            var up = new Vector3d(cosLat * cosLon, cosLat * sinLon, sinLat);
            return (BodyFixedToInertial(body, time) * QuaternionD.FromBasis(east, north, up)).Normalized;
        }

        /// <summary>Body-fixed → inertial at rotation angle 0: Z on the axis, X along axis × ecliptic north (or +X for an axis on ±Z).</summary>
        static QuaternionD ZeroAngleOrientation(Vector3d axis)
        {
            Vector3d z = axis.Normalized;
            Vector3d x = Vector3d.Cross(z, Vector3d.UnitZ);
            x = x.SqrMagnitude < 1e-24 ? Vector3d.UnitX : x.Normalized;
            Vector3d y = Vector3d.Cross(z, x);
            return QuaternionD.FromBasis(x, y, z);
        }
    }
}
