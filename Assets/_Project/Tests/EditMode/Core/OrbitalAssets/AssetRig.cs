using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.OrbitalAssets
{
    /// <summary>
    /// The orbital-asset services over the test Sun/Earth/Moon (<see cref="TestBodies"/>, the Earth's pole tilted 23.44° to the shared
    /// axes): a registry, the recorder, a two-body ephemeris, one with the Earth's J₂, and coverage over the two-body one.
    /// </summary>
    public sealed class AssetRig
    {
        /// <summary>The Earth's oblateness, EGM96: J₂ and the equatorial radius it is quoted with.</summary>
        public const double EarthJ2 = 1.08262668e-3;
        public const double EarthJ2Radius = 6_378_137.0;

        public const double Deg = MathD.DegreesToRadians;

        public AssetRig()
        {
            Catalog = TestBodies.CreateCatalog();
            Orbits = new KeplerOrbitMath();
            Frames = new BodyFrames(Catalog);
            State = new OrbitalAssetRegistryState();
            Registry = new OrbitalAssetRegistry(State);
            Recorder = new AssetRecorder(Catalog, Orbits, Frames);
            Ephemeris = new AssetEphemeris(Registry, Catalog, Orbits, Frames, new NoSecularDrift());
            WithJ2 = new AssetEphemeris(Registry, Catalog, Orbits, Frames,
                new J2SecularDrift(new[] { new BodyOblateness(TestBodies.Earth, EarthJ2, EarthJ2Radius) }));
            Coverage = new AssetCoverage(Ephemeris, Catalog, Frames);
        }

        public BodyCatalog Catalog { get; }
        public IOrbitMath Orbits { get; }
        public IBodyFrames Frames { get; }
        public OrbitalAssetRegistryState State { get; }
        public IOrbitalAssetRegistry Registry { get; }
        public IAssetRecorder Recorder { get; }
        public IAssetEphemeris Ephemeris { get; }
        public IAssetEphemeris WithJ2 { get; }
        public IAssetCoverage Coverage { get; }

        /// <summary>The Earth's north pole in the shared axes (unit).</summary>
        public Vector3d Pole => Catalog.Get(TestBodies.Earth).RotationAxis;

        /// <summary>Registers a satellite on <paramref name="orbit"/> about the Earth.</summary>
        public OrbitalAssetRecord Launch(EquatorialOrbit orbit, double epoch)
        {
            OrbitalAssetRecord record = Recorder.FromOrbit(Registry.Reserve(1), "satellite", TestBodies.Earth, orbit, epoch);
            Registry.Add(record);
            return record;
        }

        /// <summary>
        /// An orbit about the Earth by its geocentric semi-major axis and eccentricity (the recorder takes altitudes over the catalog's radius).
        /// </summary>
        public static EquatorialOrbit Orbit(double semiMajorAxis, double eccentricity, double inclination, OrbitPlacement placement) => new EquatorialOrbit(
            semiMajorAxis * (1 + eccentricity) - TestBodies.EarthRadius, semiMajorAxis * (1 - eccentricity) - TestBodies.EarthRadius, inclination, placement);

        /// <summary>The unit normal of the orbit through <paramref name="state"/>.</summary>
        public static Vector3d Normal(StateVector state) => Vector3d.Cross(state.Position, state.Velocity).Normalized;

        /// <summary>The unit direction of the ascending node on the equator whose pole is <paramref name="pole"/>.</summary>
        public static Vector3d Node(StateVector state, Vector3d pole) => Vector3d.Cross(pole, Normal(state)).Normalized;

        /// <summary>The signed angle from <paramref name="from"/> to <paramref name="to"/> about <paramref name="axis"/> (right-handed), rad.</summary>
        public static double AngleAbout(Vector3d axis, Vector3d from, Vector3d to) =>
            System.Math.Atan2(Vector3d.Dot(axis, Vector3d.Cross(from, to)), Vector3d.Dot(from, to));

        /// <summary>The angle in the orbit plane from the equator's ascending node to <paramref name="direction"/>, rad.</summary>
        public static double AngleFromNode(StateVector state, Vector3d pole, Vector3d direction) =>
            AngleAbout(Normal(state), Node(state, pole), direction);

        /// <summary>The eccentricity vector (towards periapsis) of <paramref name="state"/>.</summary>
        public static Vector3d EccentricityVector(StateVector state, double mu) =>
            Vector3d.Cross(state.Velocity, Vector3d.Cross(state.Position, state.Velocity)) / mu - state.Position.Normalized;
    }
}
