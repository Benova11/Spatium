using System.Collections.Generic;
using Spatium.Core.Math;

namespace Spatium.Core.Bodies
{
    /// <summary>
    /// Body-fixed frames of spherical, uniformly rotating bodies. Body-fixed Z is the north pole
    /// (<see cref="CelestialBodyDefinition.RotationAxis"/>); body-fixed X passes through latitude 0, longitude 0.
    /// At rotation angle 0 the body-fixed X points along <c>RotationAxis × ecliptic north</c> (for the Earth:
    /// the vernal equinox), so the Earth's <see cref="CelestialBodyDefinition.RotationAngleAtEpoch"/> is the
    /// Greenwich sidereal angle at J2000. The angle grows by 2π per sidereal period.
    /// </summary>
    public interface IBodyFrames
    {
        /// <summary>
        /// The rotation from the body's <b>inertial equatorial</b> axes to the shared inertial axes: Z the north pole, X where body-fixed X
        /// points at rotation angle 0 (for the Earth: the vernal equinox, so a node measured from this X is a right ascension).
        /// Constant in time; <see cref="BodyFixedToInertial"/> is this turned by the rotation angle about Z.
        /// </summary>
        QuaternionD EquatorToInertial(BodyId body);

        /// <summary>The rotation body-fixed → inertial axes at <paramref name="time"/>.</summary>
        QuaternionD BodyFixedToInertial(BodyId body, double time);

        /// <summary>
        /// A BCI state carried with the body's rotation from <paramref name="fromTime"/> to <paramref name="toTime"/>: the state that is,
        /// at <paramref name="toTime"/>, what <paramref name="state"/> was at <paramref name="fromTime"/> to an observer turning with the
        /// body (position and inertial velocity both turned about the pole by the angle the body turned through). Gravity and air do not
        /// care which way the body faces, so the same flight from the same pad at another hour is that flight carried this way: its
        /// orbit keeps its size and its tilt to the equator; its node moves with the body.
        /// </summary>
        Orbits.StateVector CarriedWithRotation(BodyId body, Orbits.StateVector state, double fromTime, double toTime);

        /// <summary>The BCI position of a geodetic coordinate at <paramref name="time"/>.</summary>
        Vector3d SurfacePosition(BodyId body, GeodeticCoordinate where, double time);

        /// <summary>
        /// The batch form of <see cref="SurfacePosition"/>: the BCI position of each of <paramref name="where"/> at <paramref name="time"/>
        /// into <paramref name="positions"/> (the caller's, at least as long as <paramref name="where"/>; entries past its count are
        /// left alone). The body's rotation is worked out once; it allocates nothing.
        /// </summary>
        void SurfacePositions(BodyId body, IReadOnlyList<GeodeticCoordinate> where, double time, Vector3d[] positions);

        /// <summary>Latitude, longitude and altitude (above the reference radius) of a BCI position at <paramref name="time"/>.</summary>
        GeodeticCoordinate ToGeodetic(BodyId body, Vector3d bciPosition, double time);

        /// <summary>The velocity of a point co-rotating with the body, ω × r, BCI (m/s).</summary>
        Vector3d RotationVelocityAt(BodyId body, Vector3d bciPosition);

        /// <summary>The body's spin vector ω (rad/s) in the inertial axes: along the north pole, |ω| = 2π / sidereal period.</summary>
        Vector3d AngularVelocity(BodyId body);

        /// <summary>
        /// The local surface frame at <paramref name="where"/> → inertial axes at <paramref name="time"/>. Local axes:
        /// <b>X = east, Y = north, Z = up</b> (radially out from the centre of the spherical body). At a pole, east is
        /// taken along the body-fixed direction of longitude + 90° (so the frame stays defined).
        /// </summary>
        QuaternionD LocalFrameToInertial(BodyId body, GeodeticCoordinate where, double time);
    }
}
