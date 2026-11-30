using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Orbits;
using Spatium.Core.Proving;

namespace Spatium.Tests.EditMode.Core.OrbitalAssets
{
    /// <summary>Capture: an orbit stated against the equator lands where it says, and a constellation is evenly laid out.</summary>
    public sealed class AssetRecorderTests
    {
        const double Mu = TestBodies.EarthMu;
        const double Deg = AssetRig.Deg;
        const double Epoch = TestBodies.GameEpoch;

        [Test]
        public void An_orbit_given_against_the_equator_has_that_size_tilt_node_and_periapsis()
        {
            var rig = new AssetRig();
            var placement = new OrbitPlacement(40 * Deg, 70 * Deg, 0);
            OrbitalAssetRecord record = rig.Recorder.FromOrbit(rig.Registry.Reserve(1), "satellite", TestBodies.Earth,
                new EquatorialOrbit(900e3, 300e3, 53 * Deg, placement), Epoch);

            // M = 0: at periapsis, 300 km up, moving at the vis-viva speed √(μ(2/rp − 1/a)).
            StateVector state = rig.Ephemeris.StateOf(record, Epoch);
            double rp = TestBodies.EarthRadius + 300e3, a = TestBodies.EarthRadius + 600e3;
            Assert.That(state.Position.Magnitude, Is.EqualTo(rp).Within(1e-6));
            Assert.That(state.Velocity.Magnitude, Is.EqualTo(System.Math.Sqrt(Mu * (2 / rp - 1 / a))).Within(1e-9));

            // Tilt to the Earth's equator (not to the shared ecliptic plane, where it reads differently), node from the equinox, periapsis from the node.
            Assert.That(System.Math.Acos(Vector3d.Dot(AssetRig.Normal(state), rig.Pole)), Is.EqualTo(53 * Deg).Within(1e-12));
            Vector3d equinox = rig.Frames.EquatorToInertial(TestBodies.Earth).Rotate(Vector3d.UnitX);
            Assert.That(AssetRig.AngleAbout(rig.Pole, equinox, AssetRig.Node(state, rig.Pole)), Is.EqualTo(40 * Deg).Within(1e-12));
            Assert.That(AssetRig.AngleFromNode(state, rig.Pole, state.Position), Is.EqualTo(70 * Deg).Within(1e-12));
            Assert.That(record.Elements.Inclination, Is.Not.EqualTo(53 * Deg).Within(1 * Deg), "the record's elements are ecliptic");
        }

        [Test]
        public void A_constellation_is_evenly_phased_in_each_plane_and_its_planes_evenly_spaced_in_node()
        {
            // Walker 53°: 12/3/1 at 550 km — 4 satellites per plane 90° apart, nodes 120° apart, each plane 1·360°/12 = 30° ahead of the last.
            var rig = new AssetRig();
            var records = new List<OrbitalAssetRecord>();
            OrbitalAssetId first = rig.Registry.Reserve(12);
            rig.Recorder.Constellation(first, "satellite", TestBodies.Earth, EquatorialOrbit.Circular(550e3, 53 * Deg, 10 * Deg, 5 * Deg),
                ConstellationLayout.Walker(12, 3, 1), Epoch, records);

            Assert.That(records.Count, Is.EqualTo(12));
            var states = new StateVector[12];
            rig.Ephemeris.StatesAt(records, Epoch, states);
            for (int plane = 0; plane < 3; plane++)
            {
                for (int slot = 0; slot < 4; slot++)
                {
                    int i = plane * 4 + slot;
                    Assert.That(records[i].Id, Is.EqualTo(first.Offset(i)));
                    Assert.That(states[i].Position.Magnitude, Is.EqualTo(TestBodies.EarthRadius + 550e3).Within(1e-6));

                    // Argument of latitude from the equator's node: 5° for the seed, +90° per slot, +30° per plane.
                    double expected = (5 + 90 * slot + 30 * plane) * Deg;
                    Assert.That(MathD.WrapPi(AssetRig.AngleFromNode(states[i], rig.Pole, states[i].Position) - expected), Is.EqualTo(0).Within(1e-11), $"plane {plane} slot {slot}");

                    // Same plane as its plane's first satellite; that plane's node 120° east of the previous plane's.
                    Assert.That(Vector3d.Distance(AssetRig.Normal(states[i]), AssetRig.Normal(states[plane * 4])), Is.LessThan(1e-12));
                }

                Vector3d node = AssetRig.Node(states[plane * 4], rig.Pole), firstNode = AssetRig.Node(states[0], rig.Pole);
                Assert.That(MathD.WrapPi(AssetRig.AngleAbout(rig.Pole, firstNode, node) - plane * 120 * Deg), Is.EqualTo(0).Within(1e-11));
                Assert.That(System.Math.Acos(Vector3d.Dot(AssetRig.Normal(states[plane * 4]), rig.Pole)), Is.EqualTo(53 * Deg).Within(1e-12));
            }

            // By hand: two planes tilted i whose nodes are ΔΩ apart meet at cos θ = cos²i + sin²i·cos ΔΩ; for 53° and 120°:
            // 0.362181 + 0.637819·(−0.5) = 0.043272 → θ = 87.520°.
            double between = System.Math.Acos(Vector3d.Dot(AssetRig.Normal(states[0]), AssetRig.Normal(states[4])));
            Assert.That(between / Deg, Is.EqualTo(87.520).Within(0.001));
        }

        [Test]
        public void An_ascent_that_reached_orbit_leaves_a_record_of_that_orbit_and_one_that_did_not_leaves_none()
        {
            var rig = new AssetRig();
            AscentOutcome Outcome(AscentOutcomeKind kind) => new AscentOutcome(kind, "test", 210e3, 200e3, 28.5 * Deg, 0, 0, 0, 0, 0, string.Empty, null,
                default, 0, 540, null, -1, default);

            Assert.That(rig.Recorder.TryFromAscent(rig.Registry.Reserve(1), "upper-stage", TestBodies.Earth, Outcome(AscentOutcomeKind.ReachedOrbit),
                new OrbitPlacement(1.2, 0, 0), Epoch, out OrbitalAssetRecord record), Is.True);
            double a = TestBodies.EarthRadius + 205e3;
            Assert.That(record.Elements.SemiMajorAxis, Is.EqualTo(a).Within(1e-6));
            Assert.That(record.Elements.Eccentricity, Is.EqualTo(5e3 / a).Within(1e-12));
            Assert.That(System.Math.Acos(Vector3d.Dot(AssetRig.Normal(rig.Ephemeris.StateOf(record, Epoch)), rig.Pole)), Is.EqualTo(28.5 * Deg).Within(1e-12));

            Assert.That(rig.Recorder.TryFromAscent(rig.Registry.Reserve(1), "upper-stage", TestBodies.Earth, Outcome(AscentOutcomeKind.FellShort),
                new OrbitPlacement(1.2, 0, 0), Epoch, out record), Is.False);
            Assert.That(record, Is.Null);
        }

        [Test]
        public void An_ascents_end_state_is_recorded_as_the_orbit_it_was_left_on()
        {
            // Cut-off 200 km up at the circular speed, heading 30° north of east over the equinox: a circular orbit of that radius whose
            // period is 2π√(r³/μ), found again where it was left a whole period later and a quarter of the way round a quarter period later.
            var rig = new AssetRig();
            double r = TestBodies.EarthRadius + 200e3, v = System.Math.Sqrt(Mu / r), period = MathD.TwoPi * System.Math.Sqrt(r * r * r / Mu);
            var end = new StateVector(new Vector3d(r, 0, 0), new Vector3d(0, v * System.Math.Cos(30 * Deg), v * System.Math.Sin(30 * Deg)));
            double cutOff = Epoch + 512;
            var reached = new AscentOutcome(AscentOutcomeKind.ReachedOrbit, "test", 200e3, 200e3, 0, 0, 0, 0, 0, 0, string.Empty, null, default, 0, 512, null, -1,
                new AscentEndState(TestBodies.Earth, end, cutOff));

            Assert.That(rig.Recorder.TryFromAscent(rig.Registry.Reserve(1), "upper-stage", reached, out OrbitalAssetRecord record), Is.True);
            Assert.That(record.Elements.SemiMajorAxis, Is.EqualTo(r).Within(1e-3));
            Assert.That(Vector3d.Distance(rig.Ephemeris.StateOf(record, cutOff).Position, end.Position), Is.LessThan(1e-3));
            Assert.That(Vector3d.Distance(rig.Ephemeris.StateOf(record, cutOff + period).Position, end.Position), Is.LessThan(1.0));
            Vector3d quarter = rig.Ephemeris.StateOf(record, cutOff + period / 4).Position;
            Assert.That(Vector3d.Distance(quarter, end.Velocity * (r / v)), Is.LessThan(1.0), "a quarter turn on: where the velocity pointed");

            var lost = new AscentOutcome(AscentOutcomeKind.ReachedOrbit, "test", 200e3, 200e3, 0, 0, 0, 0, 0, 0, string.Empty, null, default, 0, 512, null, -1, default);
            Assert.That(rig.Recorder.TryFromAscent(rig.Registry.Reserve(1), "upper-stage", lost, out record), Is.False, "no end state, no record");
        }
        /// <summary>
        /// Gate-4 B-6: a flight of record flown on its own world's clock is recorded as the launch it stands for by carrying its end with
        /// the Earth's rotation. A quarter of a sidereal day later the Earth has turned 90°: the same flight's orbit has the same size and
        /// the same tilt to the equator, its node 90° further east, and it is as far past its node as it was; the record's epoch is the
        /// flight time after the new lift-off.
        /// </summary>
        [Test]
        public void An_ascent_lifted_off_a_quarter_sidereal_day_later_leaves_the_same_orbit_with_its_node_90_degrees_on()
        {
            var rig = new AssetRig();
            StateVector end = rig.Ephemeris.StateOf(rig.Recorder.FromOrbit(rig.Registry.Reserve(1), "satellite", TestBodies.Earth,
                new EquatorialOrbit(320e3, 280e3, 51.6 * Deg, new OrbitPlacement(40 * Deg, 70 * Deg, 25 * Deg)), Epoch), Epoch);
            const double flightTime = 512, recordLiftOff = Epoch - flightTime;
            var flown = new AscentOutcome(AscentOutcomeKind.ReachedOrbit, "test", 320e3, 280e3, 51.6 * Deg, 0, 0, 0, 0, 0, string.Empty, null, default, 0, flightTime, null,
                -1, new AscentEndState(TestBodies.Earth, end, Epoch));
            double liftOff = recordLiftOff + 0.25 * TestBodies.EarthSiderealDay;

            Assert.That(rig.Recorder.TryFromAscent(rig.Registry.Reserve(1), "satellite", flown, liftOff, out OrbitalAssetRecord record), Is.True);
            Assert.That(record.Elements.Epoch, Is.EqualTo(liftOff + flightTime).Within(1e-6));
            StateVector carried = rig.Ephemeris.StateOf(record, liftOff + flightTime);
            Assert.That(carried.Position.Magnitude, Is.EqualTo(end.Position.Magnitude).Within(1e-3));
            Assert.That(carried.Velocity.Magnitude, Is.EqualTo(end.Velocity.Magnitude).Within(1e-6));
            Assert.That(System.Math.Acos(Vector3d.Dot(AssetRig.Normal(carried), rig.Pole)), Is.EqualTo(51.6 * Deg).Within(1e-9));
            Assert.That(AssetRig.AngleAbout(rig.Pole, AssetRig.Node(end, rig.Pole), AssetRig.Node(carried, rig.Pole)), Is.EqualTo(90 * Deg).Within(1e-6));
            Assert.That(AssetRig.AngleFromNode(carried, rig.Pole, carried.Position), Is.EqualTo(AssetRig.AngleFromNode(end, rig.Pole, end.Position)).Within(1e-9));

            // The same lift-off as the record's own: the record is the plain one.
            Assert.That(rig.Recorder.TryFromAscent(rig.Registry.Reserve(1), "satellite", flown, recordLiftOff, out OrbitalAssetRecord same), Is.True);
            Assert.That(Vector3d.Distance(rig.Ephemeris.StateOf(same, Epoch).Position, end.Position), Is.LessThan(1e-3));
        }
    }
}
