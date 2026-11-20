using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Gameplay.Hud;

namespace Spatium.Tests.EditMode.Gameplay.Hud
{
    /// <summary>The HUD model's pure parts: the speed-frame hysteresis (UX spec §2.2) and aviation angles of known attitudes.</summary>
    public sealed class HudGeometryTests
    {
        const double Ceiling = 100000, Hysteresis = 2000;
        const double Deg = System.Math.PI / 180.0;
        const double Tolerance = 1e-9;

        [Test]
        public void Speed_frame_switches_at_the_ceiling_with_hysteresis()
        {
            var frame = new SpeedFrameSelector();
            frame.Update(50000, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Surface), "starts SRF below the ceiling");

            frame.Update(100000, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Orbital), "ORB at the ceiling");
            Assert.That(frame.ChangedThisUpdate, Is.True);

            frame.Update(99000, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Orbital), "inside the 2 km band: no flicker");

            frame.Update(97900, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Surface), "back to SRF below ceiling − 2 km");
        }

        [Test]
        public void A_manual_toggle_holds_until_the_next_crossing()
        {
            var frame = new SpeedFrameSelector();
            frame.Update(50000, Ceiling, Hysteresis);
            frame.Toggle();
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Orbital));

            frame.Update(60000, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Orbital), "held while no crossing happens");

            frame.Update(101000, Ceiling, Hysteresis);
            frame.Toggle();
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Surface), "toggled again above the ceiling");
            frame.Update(97000, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Surface), "the downward crossing hands back to automatic (SRF)");
            frame.Update(101000, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Orbital), "and the next upward crossing switches as usual");
        }

        /// <summary>A vehicle over the equator at +X of a body spinning about +Z: up = X, north = Z, east = Y.</summary>
        static AttitudeAngles AnglesOf(QuaternionD attitude)
        {
            LocalAttitude.Frame(new Vector3d(6.4e6, 0, 0), Vector3d.UnitZ, out Vector3d east, out Vector3d north, out Vector3d up);
            Assert.That((east - Vector3d.UnitY).Magnitude, Is.LessThan(Tolerance), "east");
            Assert.That((north - Vector3d.UnitZ).Magnitude, Is.LessThan(Tolerance), "north");
            return LocalAttitude.Angles(attitude, east, north, up);
        }

        [Test]
        public void Level_flight_east_reads_heading_90_pitch_0_roll_0()
        {
            // Nose (+Z) east, top (+Y) up.
            AttitudeAngles angles = AnglesOf(QuaternionD.LookRotation(Vector3d.UnitY, Vector3d.UnitX));
            Assert.That(angles.Heading, Is.EqualTo(90 * Deg).Within(Tolerance));
            Assert.That(angles.Pitch, Is.EqualTo(0).Within(Tolerance));
            Assert.That(angles.Roll, Is.EqualTo(0).Within(Tolerance));
        }

        [Test]
        public void Nose_up_30_rolled_right_20_heading_north()
        {
            // Nose 30° above the horizon towards north; then rolled 20° right about the nose.
            Vector3d nose = Vector3d.UnitZ * System.Math.Cos(30 * Deg) + Vector3d.UnitX * System.Math.Sin(30 * Deg);
            Vector3d top = Vector3d.UnitX * System.Math.Cos(30 * Deg) - Vector3d.UnitZ * System.Math.Sin(30 * Deg);
            QuaternionD level = QuaternionD.LookRotation(nose, top);
            // Rolling right turns the top towards the right wing (nose × top), a positive turn about the nose.
            QuaternionD rolled = QuaternionD.AxisAngle(nose, 20 * Deg) * level;

            AttitudeAngles angles = AnglesOf(rolled);
            Assert.That(angles.Heading, Is.EqualTo(0).Within(Tolerance), "north");
            Assert.That(angles.Pitch, Is.EqualTo(30 * Deg).Within(Tolerance));
            Assert.That(angles.Roll, Is.EqualTo(20 * Deg).Within(Tolerance));

            Vector3d rightWing = Vector3d.Cross(nose, top);
            Vector3d rolledTop = rolled.Rotate(Vector3d.UnitY);
            Assert.That(Vector3d.Dot(rolledTop, rightWing), Is.GreaterThan(0), "positive roll leans the top right");
        }

        [Test]
        public void Nose_down_heading_west()
        {
            Vector3d west = -Vector3d.UnitY;
            Vector3d nose = west * System.Math.Cos(45 * Deg) - Vector3d.UnitX * System.Math.Sin(45 * Deg);
            Vector3d top = west * System.Math.Sin(45 * Deg) + Vector3d.UnitX * System.Math.Cos(45 * Deg);
            AttitudeAngles angles = AnglesOf(QuaternionD.LookRotation(nose, top));
            Assert.That(angles.Heading, Is.EqualTo(270 * Deg).Within(Tolerance));
            Assert.That(angles.Pitch, Is.EqualTo(-45 * Deg).Within(Tolerance));
            Assert.That(angles.Roll, Is.EqualTo(0).Within(Tolerance));
        }
    }
}
