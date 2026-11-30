using System;
using System.Linq;
using NUnit.Framework;
using Spatium.Company.State;
using Spatium.Core.Math;
using Spatium.Core.OrbitalAssets;
using Spatium.Gameplay.Company.Board;
using Spatium.Gameplay.Company.Watch;
using Spatium.Tests.EditMode.Company;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.OrbitalAssets;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Gameplay.Company
{
    /// <summary>
    /// The Board's map (S8 T4) against orbits known by hand: a circular orbit recorded at a tilt, a node and a place in it is drawn
    /// where two-body motion puts it — in the Earth's equatorial axes, in Earth radii — on the company's day and a day later; it is
    /// the company's by the key its record carries; and a record that is nobody's is not drawn.
    /// </summary>
    public sealed class BoardMapTests
    {
        const double Deg = MathD.DegreesToRadians, Altitude = 550_000.0, Tilt = 53 * Deg, Node = 40 * Deg, Phase = 10 * Deg;

        sealed class Rig
        {
            public readonly AssetRig Sky = new AssetRig();
            public readonly CompanyRig Company = CompanyRig.Real();
            public readonly WatchCalendar Calendar = new WatchCalendar(TestBodies.GameEpoch, WatchSettings.Default);
            public readonly BoardMap Map;

            public Rig()
            {
                Company.Start("map");
                Map = new BoardMap(new BoardMapSky(Sky.Registry, Sky.Ephemeris, Sky.Catalog, Sky.Frames, Sky.Orbits, TestVehicles.Cape),
                    new BoardMapCompany(Company.Record, Company.Network, Company.Scenario), Calendar, BoardSettings.Default);
            }

            /// <summary>The opening flight's record of <paramref name="kind"/>, on the test orbit as of the company's first day.</summary>
            public void Leave(string kind) => LeaveTagged(WatchAssetLog.Kind(kind, WatchAssetLog.KeyOf(Company.State.Flights[0])));

            public void LeaveTagged(string tag) => Sky.Registry.Add(Sky.Recorder.FromOrbit(Sky.Registry.Reserve(1), tag, TestBodies.Earth,
                EquatorialOrbit.Circular(Altitude, Tilt, Node, Phase), Calendar.SceneTime(0)));
        }

        /// <summary>Where a circular orbit's satellite is, <paramref name="fromNode"/> round from its ascending node (equatorial axes, the orbit's radius = 1).</summary>
        static Vector3d OnOrbit(double fromNode) => new Vector3d(
            Math.Cos(Node) * Math.Cos(fromNode) - Math.Sin(Node) * Math.Sin(fromNode) * Math.Cos(Tilt),
            Math.Sin(Node) * Math.Cos(fromNode) + Math.Cos(Node) * Math.Sin(fromNode) * Math.Cos(Tilt),
            Math.Sin(fromNode) * Math.Sin(Tilt));

        [Test]
        public void A_satellite_is_drawn_where_its_orbit_puts_it_on_the_companys_day()
        {
            var rig = new Rig();
            rig.Leave(WatchAssetLog.SatelliteKind);
            double radius = (TestBodies.EarthRadius + Altitude) / TestBodies.EarthRadius;

            MapAsset asset = rig.Map.Read(0).Assets.Single();
            Assert.That(asset.PeriapsisAltitude, Is.EqualTo(Altitude).Within(1.0));
            Assert.That(asset.ApoapsisAltitude, Is.EqualTo(Altitude).Within(1.0));
            Assert.That(asset.Inclination, Is.EqualTo(Tilt).Within(1e-9), "the tilt to the equator, not to the ecliptic the elements are kept in");
            Vector3d expected = OnOrbit(Phase) * radius;
            Assert.That(asset.X, Is.EqualTo(expected.X).Within(1e-5));
            Assert.That(asset.Y, Is.EqualTo(expected.Y).Within(1e-5));
            Assert.That(asset.Z, Is.EqualTo(expected.Z).Within(1e-5));

            // A day on: it has gone round n·t further (two-body: n = √(μ/a³)).
            double a = TestBodies.EarthRadius + Altitude, turned = Phase + Math.Sqrt(TestBodies.EarthMu / (a * a * a)) * TestBodies.Day;
            MapAsset later = rig.Map.Read(1).Assets.Single();
            Vector3d then = OnOrbit(turned) * radius;
            Assert.That(later.X, Is.EqualTo(then.X).Within(1e-4));
            Assert.That(later.Y, Is.EqualTo(then.Y).Within(1e-4));
            Assert.That(later.Z, Is.EqualTo(then.Z).Within(1e-4));

            // Its orbit: one turn from where it is, every point at the orbit's radius, reaching the latitude of its tilt.
            float[] path = later.Path;
            Assert.That(path.Length, Is.EqualTo(3 * BoardSettings.Default.OrbitPathPoints));
            Assert.That(new Vector3d(path[0], path[1], path[2]).Magnitude, Is.EqualTo(radius).Within(1e-5));
            Assert.That(path[0], Is.EqualTo(later.X).Within(1e-6));
            double highest = 0;
            for (int p = 0; p < path.Length; p += 3)
            {
                Assert.That(new Vector3d(path[p], path[p + 1], path[p + 2]).Magnitude, Is.EqualTo(radius).Within(1e-5));
                highest = Math.Max(highest, path[p + 2]);
            }

            Assert.That(highest, Is.EqualTo(radius * Math.Sin(Tilt)).Within(1e-3));
            Assert.That(rig.Map.Read(1).Reach, Is.EqualTo(radius).Within(1e-5));
        }

        [Test]
        public void A_record_is_the_companys_by_the_flight_its_key_names_and_a_strangers_is_not_drawn()
        {
            var rig = new Rig();
            rig.Leave(WatchAssetLog.SatelliteKind);
            rig.Leave(WatchAssetLog.UpperStageKind);
            rig.LeaveTagged("debris:something");
            rig.LeaveTagged("untagged");
            FlightRecord opening = rig.Company.State.Flights[0];
            OwnAsset own = rig.Company.State.Assets.Single(x => x.Id == opening.OwnAssetId);

            BoardMapView view = rig.Map.Read(0);
            Assert.That(view.Assets.Count, Is.EqualTo(2), "a record whose tag the map does not know is nobody's");
            MapAsset satellite = view.Assets.Single(x => x.Kind == MapAssetKind.Satellite), stage = view.Assets.Single(x => x.Kind == MapAssetKind.UpperStage);
            Assert.That(satellite.OwnName, Is.EqualTo(own.Name));
            Assert.That(satellite.FlightNumber, Is.EqualTo(opening.Number));
            Assert.That(satellite.DesignName, Is.EqualTo(opening.DesignName));
            Assert.That(satellite.IncomeMPerMonth, Is.EqualTo(own.TrialIncomeMPerMonth), "the trial contract's income is the satellite's");
            Assert.That(stage.OwnName, Is.Empty, "a spent stage is not the satellite");
            Assert.That(stage.IncomeMPerMonth, Is.EqualTo(0));
            Assert.That(stage.FlightNumber, Is.EqualTo(opening.Number));
            Assert.That(satellite.Key, Is.Not.EqualTo(stage.Key));

            // The Sun stands where the Earth's own orbit says: a unit vector, in the ecliptic — tilted to the equator by no more than the obliquity.
            var sun = new Vector3d(view.SunX, view.SunY, view.SunZ);
            Assert.That(sun.Magnitude, Is.EqualTo(1.0).Within(1e-5));
            Assert.That(Math.Abs(Math.Asin(sun.Z)), Is.LessThanOrEqualTo(TestBodies.EarthObliquity + 1e-6));
            // The launch site is on the surface, at its latitude.
            var site = new Vector3d(view.SiteX, view.SiteY, view.SiteZ);
            Assert.That(Math.Asin(site.Z / site.Magnitude), Is.EqualTo(TestVehicles.Cape.Location.Latitude).Within(1e-5));
            Assert.That(site.Magnitude, Is.EqualTo(1.0).Within(1e-5));
        }
    }
}
