using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Vehicles
{
    /// <summary>The orbit reader against analytic values for a circular, due-east low orbit.</summary>
    public sealed class OrbitReaderTests
    {
        const double Altitude = 300000;
        static readonly double Latitude = 28.5 * MathD.DegreesToRadians;

        /// <summary>A pod in a circular orbit at <see cref="Altitude"/>, crossing <see cref="Latitude"/> heading due east, nose east, crew-up up.</summary>
        static (TestSimulation, VehicleState) CircularDueEast(double time)
        {
            TestSimulation sim = TestSimulation.Earth();
            sim.Universe.Restore(time, 0, 0);
            var where = new GeodeticCoordinate(Latitude, 1.1, Altitude);
            Vector3d r = sim.Frames.SurfacePosition(TestBodies.Earth, where, time);
            QuaternionD local = sim.Frames.LocalFrameToInertial(TestBodies.Earth, where, time);
            Vector3d east = local.Rotate(Vector3d.UnitX);
            Vector3d up = local.Rotate(Vector3d.UnitZ);
            Vector3d v = east * System.Math.Sqrt(TestBodies.EarthMu / r.Magnitude);
            QuaternionD noseEast = QuaternionD.LookRotation(east, up);
            VehicleState pod = sim.Factory.Create(TestParts.PodOnly(),
                new VehiclePlacement(TestBodies.Earth, new StateVector(r, v), noseEast, Vector3d.Zero, Situation.Flying));
            return (sim, pod);
        }

        [Test]
        public void Circular_due_east_orbit_reads_its_altitude_period_and_the_launch_latitude_as_inclination()
        {
            (TestSimulation sim, VehicleState pod) = CircularDueEast(1.0e5);
            Assert.That(sim.Orbits.TryGet(pod.Id, out OrbitReadout readout), Is.True);

            double r = TestBodies.EarthRadius + Altitude;
            double speed = System.Math.Sqrt(TestBodies.EarthMu / r);
            OrbitShape orbit = readout.Orbit;
            Assert.That(readout.ReferenceBody, Is.EqualTo(TestBodies.Earth));
            Assert.That(orbit.ApoapsisAltitude, Is.EqualTo(Altitude).Within(1e-3), "Ap");
            Assert.That(orbit.PeriapsisAltitude, Is.EqualTo(Altitude).Within(1e-3), "Pe");
            Assert.That(orbit.SemiMajorAxis, Is.EqualTo(r).Within(1e-3));
            Assert.That(orbit.Eccentricity, Is.LessThan(1e-12));
            Assert.That(orbit.Period, Is.EqualTo(MathD.TwoPi * System.Math.Sqrt(r * r * r / TestBodies.EarthMu)).Within(1e-6));
            Assert.That(orbit.Inclination, Is.EqualTo(Latitude).Within(1e-12), "due east at latitude φ ⇒ i = φ");
            Assert.That(orbit.IsClosed, Is.True);

            double groundSpeed = MathD.TwoPi / TestBodies.EarthSiderealDay * r * System.Math.Cos(Latitude);
            Assert.That(readout.Local.Altitude, Is.EqualTo(Altitude).Within(1e-6));
            Assert.That(readout.Local.OrbitalSpeed, Is.EqualTo(speed).Within(1e-9));
            Assert.That(readout.Local.SurfaceSpeed, Is.EqualTo(speed - groundSpeed).Within(1e-9), "surface speed = inertial − ω×r (both east)");
            Assert.That(readout.Local.VerticalSpeed, Is.EqualTo(0).Within(1e-9));
            Assert.That(readout.Local.Heading, Is.EqualTo(0.5 * System.Math.PI).Within(1e-12), "heading east");
            Assert.That(readout.Local.Pitch, Is.EqualTo(0).Within(1e-12), "level");
            Assert.That(readout.Local.Roll, Is.EqualTo(0).Within(1e-12), "wings level");

            // Nose on prograde: in the vehicle frame prograde is +Z, radial-out is crew-up (+Y), and the orbit normal
            // (r × v = up × east = north) is +X.
            Assert.That(Vector3d.Distance(readout.OrbitalDirections.Prograde, Vector3d.UnitZ), Is.LessThan(1e-12));
            Assert.That(Vector3d.Distance(readout.OrbitalDirections.Radial, Vector3d.UnitY), Is.LessThan(1e-12));
            Assert.That(Vector3d.Distance(readout.OrbitalDirections.Normal, Vector3d.UnitX), Is.LessThan(1e-12));
            Assert.That(Vector3d.Distance(readout.SurfaceDirections.Prograde, Vector3d.UnitZ), Is.LessThan(1e-12), "surface prograde is east too");
        }

        [Test]
        public void Rolling_right_reads_positive_roll()
        {
            // Nose east, then rolled 20° so crew-up leans to the vehicle's right (nose × crew-up, i.e. south here).
            (TestSimulation sim, VehicleState pod) = CircularDueEast(1.0e5);
            Vector3d nose = pod.Attitude.Rotate(Vector3d.UnitZ);
            Vector3d crewUp = pod.Attitude.Rotate(Vector3d.UnitY);
            Vector3d right = Vector3d.Cross(nose, crewUp);
            pod.Attitude = QuaternionD.AxisAngle(nose, 20 * MathD.DegreesToRadians) * pod.Attitude;
            Assert.That(Vector3d.Dot(pod.Attitude.Rotate(Vector3d.UnitY), right), Is.GreaterThan(0), "crew-up leans right");

            Assert.That(sim.Orbits.TryGet(pod.Id, out OrbitReadout readout), Is.True);
            Assert.That(readout.Local.Roll, Is.EqualTo(20 * MathD.DegreesToRadians).Within(1e-9));
            Assert.That(readout.Local.Heading, Is.EqualTo(0.5 * System.Math.PI).Within(1e-9), "rolling leaves the heading");
        }

        [Test]
        public void Time_to_apoapsis_and_periapsis_of_an_elliptic_orbit_match_Kepler()
        {
            TestSimulation sim = TestSimulation.Earth();
            double rp = TestBodies.EarthRadius + 200000, ra = TestBodies.EarthRadius + 1000000;
            double a = 0.5 * (rp + ra);
            double vp = System.Math.Sqrt(TestBodies.EarthMu * (2 / rp - 1 / a));
            VehicleState pod = sim.Spawn(TestParts.PodOnly(), new Vector3d(rp, 0, 0), new Vector3d(0, vp, 0), QuaternionD.Identity, Situation.Flying);

            Assert.That(sim.Orbits.TryGet(pod.Id, out OrbitReadout readout), Is.True);
            double period = MathD.TwoPi * System.Math.Sqrt(a * a * a / TestBodies.EarthMu);
            Assert.That(readout.Orbit.ApoapsisAltitude, Is.EqualTo(1000000).Within(1e-3));
            Assert.That(readout.Orbit.PeriapsisAltitude, Is.EqualTo(200000).Within(1e-3));
            Assert.That(readout.Orbit.TimeToApoapsis, Is.EqualTo(0.5 * period).Within(1e-6));
            double toPe = readout.Orbit.TimeToPeriapsis;
            Assert.That(System.Math.Min(toPe, period - toPe), Is.LessThan(1e-6), "at periapsis now");
        }
    }
}
