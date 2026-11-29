using System;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>
    /// Where an orbit of a given size and tilt sits: its plane's node and the place in the orbit, in the body's inertial equatorial
    /// axes (<see cref="Bodies.IBodyFrames.EquatorToInertial"/>). Radians.
    /// </summary>
    public readonly struct OrbitPlacement
    {
        public OrbitPlacement(double nodeAngle, double argumentOfPeriapsis, double meanAnomaly)
        {
            NodeAngle = nodeAngle;
            ArgumentOfPeriapsis = argumentOfPeriapsis;
            MeanAnomaly = meanAnomaly;
        }

        /// <summary>Ω: the ascending node on the equator, from the equatorial X (the Earth's right ascension of the node).</summary>
        public readonly double NodeAngle;

        /// <summary>ω: from the ascending node to periapsis, in the plane (from the node itself for a circular orbit).</summary>
        public readonly double ArgumentOfPeriapsis;

        /// <summary>M at the epoch.</summary>
        public readonly double MeanAnomaly;
    }

    /// <summary>
    /// An orbit as a flight states it (<see cref="Proving.AscentOutcome"/>, a constellation shell): apoapsis and periapsis <b>altitudes</b>
    /// over the body's reference radius (m), the inclination <b>to the body's equator</b> (rad), and its <see cref="OrbitPlacement"/>.
    /// <see cref="IAssetRecorder"/> turns it into the record's ecliptic elements.
    /// </summary>
    public readonly struct EquatorialOrbit
    {
        public EquatorialOrbit(double apoapsisAltitude, double periapsisAltitude, double inclination, OrbitPlacement placement)
        {
            if (!(apoapsisAltitude >= periapsisAltitude))
            {
                throw new ArgumentOutOfRangeException(nameof(apoapsisAltitude), "The apoapsis is not below the periapsis.");
            }

            ApoapsisAltitude = apoapsisAltitude;
            PeriapsisAltitude = periapsisAltitude;
            Inclination = inclination;
            Placement = placement;
        }

        /// <summary>A circular orbit at <paramref name="altitude"/>; <paramref name="phase"/> is the angle from the ascending node at the epoch.</summary>
        public static EquatorialOrbit Circular(double altitude, double inclination, double nodeAngle, double phase) =>
            new EquatorialOrbit(altitude, altitude, inclination, new OrbitPlacement(nodeAngle, 0.0, phase));

        public readonly double ApoapsisAltitude;
        public readonly double PeriapsisAltitude;

        /// <summary>To the body's equator, rad, in [0, π].</summary>
        public readonly double Inclination;

        public readonly OrbitPlacement Placement;
    }

    /// <summary>
    /// How a constellation fills its shell: <see cref="Planes"/> planes with their nodes evenly spaced round the whole equator (2π/P
    /// apart), <see cref="SatellitesPerPlane"/> satellites evenly phased in each (2π/N apart in mean anomaly, so evenly spaced in time),
    /// and each plane's satellites shifted by <see cref="PhaseStepBetweenPlanes"/> from the plane before.
    /// </summary>
    public readonly struct ConstellationLayout
    {
        public ConstellationLayout(int planes, int satellitesPerPlane, double phaseStepBetweenPlanes)
        {
            if (planes < 1 || satellitesPerPlane < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(planes), "A constellation has at least one plane and one satellite in it.");
            }

            Planes = planes;
            SatellitesPerPlane = satellitesPerPlane;
            PhaseStepBetweenPlanes = phaseStepBetweenPlanes;
        }

        /// <summary>A Walker delta pattern i: t/p/f — t satellites in p planes, adjacent planes phased by f·2π/t.</summary>
        public static ConstellationLayout Walker(int total, int planes, int phasing)
        {
            if (planes < 1 || total < planes || total % planes != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(total), "A Walker pattern has the same number of satellites in every plane.");
            }

            return new ConstellationLayout(planes, total / planes, phasing * (2.0 * System.Math.PI) / total);
        }

        public readonly int Planes;
        public readonly int SatellitesPerPlane;

        /// <summary>The mean-anomaly shift from one plane to the next, rad.</summary>
        public readonly double PhaseStepBetweenPlanes;

        public int Count => Planes * SatellitesPerPlane;
    }
}
