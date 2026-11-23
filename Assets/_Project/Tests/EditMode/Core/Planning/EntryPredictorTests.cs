using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Terrain;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Planning
{
    /// <summary>
    /// The entry read-out on any path (M5 brief finding 3, §B, §H): a return conic about the Earth with no encounter (as a Moon → Earth plan
    /// leaves it) reads its interface time, γ_EI and v_EI from (ε, h) to 1e-6 rad, its corridor fit and its landing point at the nominal
    /// range; a return from low orbit is captured, never "too shallow"; an off-corridor return is too steep or too shallow.
    /// </summary>
    public sealed class EntryPredictorTests
    {
        const double Deg = MathD.DegreesToRadians;
        static readonly double Mu = TestBodies.EarthMu, R = TestBodies.EarthRadius, Interface = 121_900;

        [Test]
        public void A_return_from_the_Moon_without_an_encounter_reads_its_entry_and_landing_point()
        {
            Rig rig = new Rig();
            StateVector start = FromApoapsis(300_000_000, R + 40_000);
            EntryPrediction entry = rig.Predict(start);

            double energy = 0.5 * start.Velocity.SqrMagnitude - Mu / start.Position.Magnitude;
            double momentum = Vector3d.Cross(start.Position, start.Velocity).Magnitude;
            double gamma = EntryCorridor.FlightPathAngle(Mu, energy, momentum, R + Interface);
            double speed = System.Math.Sqrt(2 * (energy + Mu / (R + Interface)));
            EntryFootprint footprint = rig.Catalog.Get(TestBodies.Earth).Atmosphere.Entry.Footprint;
            TestContext.WriteLine($"EI in {(entry.InterfaceTime - 0) / 86400:F3} d: γ {entry.FlightPathAngle / Deg:F4}° (energy {gamma / Deg:F4}°), v {entry.Speed:F2} m/s, " +
                                  $"rel {entry.RelativeSpeed:F1} m/s γ_rel {entry.RelativeFlightPathAngle / Deg:F3}°, {entry.Fit}, Pe {entry.PeriapsisAltitude / 1000:F2} km, " +
                                  $"landing {entry.LandingPoint.Latitude / Deg:F2}, {entry.LandingPoint.Longitude / Deg:F2} {entry.LandingKind}");

            Assert.That(entry.HasEntry, Is.True);
            Assert.That(entry.Body, Is.EqualTo(TestBodies.Earth));
            Assert.That(entry.FlightPathAngle, Is.EqualTo(gamma).Within(1e-6), "γ_EI from (ε, h) vs the propagated state at r_EI (brief §H)");
            Assert.That(entry.Speed, Is.EqualTo(speed).Within(1e-3));
            Assert.That(entry.InterfaceState.Position.Magnitude, Is.EqualTo(R + Interface).Within(0.01), "the interface radius");
            Assert.That(entry.SuperCircular, Is.True);
            Assert.That(entry.Fit, Is.EqualTo(EntryCorridorFit.InCorridor));
            Assert.That(entry.PeriapsisAltitude, Is.EqualTo(40_000).Within(1));
            Assert.That(entry.HasLandingPoint, Is.True);
            Assert.That(Distance(entry.InterfacePoint, entry.LandingPoint), Is.EqualTo(footprint.NominalRange).Within(1), "the nominal range along the track");
            Assert.That(Distance(entry.InterfacePoint, entry.FootprintShort), Is.EqualTo(footprint.ShortRange).Within(1));
            Assert.That(Distance(entry.InterfacePoint, entry.FootprintLong), Is.EqualTo(footprint.LongRange).Within(1));
            Assert.That(entry.LandingTime, Is.EqualTo(entry.InterfaceTime + footprint.Duration).Within(1e-6));
            Assert.That(entry.LandingKind, Is.EqualTo(SurfaceKind.Water), "the rig's sea is everywhere");
        }

        /// <summary>A deorbit from 200 km circular to a 30 km perigee enters at γ ≈ −1.5°, below circular speed: captured, not "too shallow".</summary>
        [Test]
        public void A_return_from_low_orbit_is_captured_not_too_shallow()
        {
            EntryPrediction entry = new Rig().Predict(FromApoapsis(R + 200_000, R + 30_000));
            TestContext.WriteLine($"LEO: γ {entry.FlightPathAngle / Deg:F3}°, v {entry.Speed:F1} m/s, {entry.Fit}");
            Assert.That(entry.FlightPathAngle, Is.InRange(-2.5 * Deg, -0.5 * Deg));
            Assert.That(entry.FlightPathAngle, Is.GreaterThan(-5.2 * Deg), "shallower than the lunar corridor's edge");
            Assert.That(entry.SuperCircular, Is.False);
            Assert.That(entry.Fit, Is.EqualTo(EntryCorridorFit.Captures));
        }

        /// <summary>Lunar returns off the corridor: perigee 80 km → too shallow (skips), perigee −50 km → too steep.</summary>
        [Test]
        public void Lunar_returns_off_the_corridor_are_too_shallow_or_too_steep()
        {
            var rig = new Rig();
            EntryPrediction shallow = rig.Predict(FromApoapsis(300_000_000, R + 80_000));
            EntryPrediction steep = rig.Predict(FromApoapsis(300_000_000, R - 50_000));
            TestContext.WriteLine($"Pe 80 km: γ {shallow.FlightPathAngle / Deg:F2}° {shallow.Fit}; Pe −50 km: γ {steep.FlightPathAngle / Deg:F2}° {steep.Fit}");
            Assert.That(shallow.Fit, Is.EqualTo(EntryCorridorFit.TooShallow));
            Assert.That(steep.Fit, Is.EqualTo(EntryCorridorFit.TooSteep));
        }

        /// <summary>A state at apoapsis <paramref name="apoapsis"/> (on −X, moving +Y in the equator) of a conic with periapsis <paramref name="periapsis"/>.</summary>
        static StateVector FromApoapsis(double apoapsis, double periapsis) =>
            new StateVector(new Vector3d(-apoapsis, 0, 0), new Vector3d(0, -System.Math.Sqrt(2 * Mu * periapsis / (apoapsis * (apoapsis + periapsis))), 0));

        static double Distance(GeodeticCoordinate a, GeodeticCoordinate b)
        {
            double sinLat = System.Math.Sin(0.5 * (b.Latitude - a.Latitude));
            double sinLon = System.Math.Sin(0.5 * MathD.WrapPi(b.Longitude - a.Longitude));
            double h = sinLat * sinLat + System.Math.Cos(a.Latitude) * System.Math.Cos(b.Latitude) * sinLon * sinLon;
            return 2 * System.Math.Asin(System.Math.Min(1, System.Math.Sqrt(h))) * R;
        }

        /// <summary>The planar Earth–Moon world (the Moon on +X at t = 0, far from these returns), its 1976 air and a sea everywhere.</summary>
        sealed class Rig
        {
            readonly TestSimulation _sim = TestSimulation.PlanarVacuum(null);
            readonly EntryPredictor _predictor;

            public Rig()
            {
                var masks = new LandSeaMaskRegistry();
                masks.Register(TestBodies.Earth, new LandSeaMask(8, 4, 67.5 * Deg, -157.5 * Deg, -45 * Deg, 45 * Deg, new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }));
                _predictor = new EntryPredictor(_sim.Catalog, _sim.OrbitMath, _sim.Frames, new LandSeaTerrain(_sim.Terrain, masks), _sim.Corridor);
            }

            public BodyCatalog Catalog => _sim.Catalog;

            public EntryPrediction Predict(StateVector start)
            {
                var prediction = new TrajectoryPrediction();
                _sim.Predictor.Predict(TestBodies.Earth, start, 0, 4, 10 * 86400.0, prediction);
                var entry = new EntryPrediction();
                _predictor.Predict(prediction, entry);
                return entry;
            }
        }
    }
}
