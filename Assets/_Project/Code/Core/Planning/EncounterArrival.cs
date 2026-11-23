using Spatium.Core.Math;

namespace Spatium.Core.Planning
{
    /// <summary>One planned encounter's numbers, copied out of the shared <see cref="EncounterReadout"/> (S5 T8: one home for the outbound solvers).</summary>
    public readonly struct EncounterArrival
    {
        public EncounterArrival(EncounterReadout readout, Vector3d planeNormal)
        {
            Kind = readout.Kind;
            Periselene = readout.PeriapsisAltitude;
            Time = readout.PeriapsisTime;
            Speed = readout.PeriapsisSpeed;
            SoiEntry = readout.SoiEntryTime;
            Retrograde = readout.IsRetrograde;
            ReturnPerigee = readout.HasReturn ? readout.ReturnPeriapsisAltitude : double.NaN;
            FreeReturn = readout.IsFreeReturn;
            VInfinity = readout.VInfinity;
            Inclination = readout.Inclination;
            PlaneNormal = planeNormal;
        }

        public EncounterKind Kind { get; }

        /// <summary>The closest approach's altitude above the target's datum, m.</summary>
        public double Periselene { get; }

        /// <summary>The closest approach's time, s.</summary>
        public double Time { get; }

        /// <summary>The speed at the closest approach, target-relative, m/s.</summary>
        public double Speed { get; }

        public double SoiEntry { get; }
        public bool Retrograde { get; }

        /// <summary>The return perigee above the parent's datum, m; NaN without a return.</summary>
        public double ReturnPerigee { get; }

        public bool FreeReturn { get; }
        public double VInfinity { get; }
        public double Inclination { get; }

        /// <summary>The target-centred orbit's unit normal (inertial); zero without a patch about the target.</summary>
        public Vector3d PlaneNormal { get; }

        /// <summary>The path reaches the target's sphere of influence (or its surface) with a periselene.</summary>
        public bool Encounters => (Kind == EncounterKind.SphereOfInfluence || Kind == EncounterKind.Impact) && !double.IsNaN(Periselene);
    }

    /// <summary>A pass over a surface site in orbit: when the vehicle is closest to it, how far off its ground track the site lies, the Sun there.</summary>
    public readonly struct SitePass
    {
        public SitePass(double time, double crossrange, double sun, double sunOffTail)
        {
            Time = time;
            Crossrange = crossrange;
            Sun = sun;
            SunOffTail = sunOffTail;
        }

        public double Time { get; }

        /// <summary>The site's distance from the orbit plane along the surface (signed, + on the orbit normal's side), m.</summary>
        public double Crossrange { get; }

        /// <summary>The Sun's elevation over the site then, rad.</summary>
        public double Sun { get; }

        /// <summary>
        /// The Sun's azimuth over the site off the approach's tail then, rad in [0, π]: 0 with the Sun dead behind the vehicle (its ground track
        /// heading reversed), π with it dead ahead (<see cref="ISitePassPlanner.SunOffTail"/>).
        /// </summary>
        public double SunOffTail { get; }
    }

    /// <summary>A surface site on a body (latitude and longitude, rad; the altitude unused).</summary>
    public readonly struct SurfaceSite
    {
        public SurfaceSite(Spatium.Core.Bodies.BodyId body, double latitude, double longitude)
        {
            Body = body;
            Latitude = latitude;
            Longitude = longitude;
        }

        public Spatium.Core.Bodies.BodyId Body { get; }
        public double Latitude { get; }
        public double Longitude { get; }
        public Spatium.Core.Bodies.GeodeticCoordinate Coordinate => new Spatium.Core.Bodies.GeodeticCoordinate(Latitude, Longitude, 0);
    }
}
