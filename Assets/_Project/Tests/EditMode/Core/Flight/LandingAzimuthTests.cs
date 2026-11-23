using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// The landing azimuth (S6 T11). DESCENT's roll reference is level, 90° in azimuth from the Sun's (the setting's default), so a level boom
    /// along it is square to the Sun: x̂·ŝ = 0 and x̂·û = 0 exactly. With the setting at 0° it lies along the Sun's azimuth (the worst heading).
    /// The pointing hold then puts the nose on the commanded direction and +X along the reference's part square to it, an exact basis.
    /// </summary>
    public sealed class LandingAzimuthTests
    {
        [Test]
        public void The_booms_are_laid_level_and_square_to_the_Sun_and_the_hold_rolls_to_them()
        {
            var sim = TestSimulation.EarthAndMoon(TestLv9.Catalog(), new HeightFieldRegistry());
            double time = sim.Universe.Time;
            Vector3d position = sim.Frames.SurfacePosition(TestBodies.Moon, new Spatium.Core.Bodies.GeodeticCoordinate(0.7 * MathD.DegreesToRadians, 0.41, 15e3), time);
            Vector3d up = position.Normalized, sun = sim.Sunlight.At(TestBodies.Moon, position, time).Direction;

            Vector3d boom = new LandingAzimuth(sim.Sunlight, sim.DescentSettings).BoomDirection(TestBodies.Moon, position, time);
            Assert.That(boom.Magnitude, Is.EqualTo(1.0).Within(1e-12));
            Assert.That(Vector3d.Dot(boom, up), Is.EqualTo(0.0).Within(1e-12), "level");
            Assert.That(Vector3d.Dot(boom, sun), Is.EqualTo(0.0).Within(1e-12), "square to the Sun: sin ψ = 1 for a wing turning about it");

            Vector3d level = (sun - up * Vector3d.Dot(sun, up)).Normalized;
            Vector3d along = new LandingAzimuth(sim.Sunlight, AlongSun(sim.DescentSettings)).BoomDirection(TestBodies.Moon, position, time);
            Assert.That(Vector3d.Dot(along, level), Is.EqualTo(1.0).Within(1e-12), "0°: along the Sun's azimuth");

            // The hold: nose along a braking direction (level, square to the boom), +X onto the boom.
            Vector3d nose = Vector3d.Cross(up, boom).Normalized * 0.98 + up * 0.2;
            var vehicle = new VehicleState { Attitude = QuaternionD.AxisAngle(up, 2.0) };
            ControlInput input = default(ControlInput).Commanded(1.0, AttitudeMode.HoldDirection, nose).WithRollReference(boom);
            Assert.That(new PointAlongAttitude(new HoldDirectionSource(), 1).TryGetTarget(vehicle, in input, out AttitudeCommand command), Is.True);
            Vector3d z = command.Target.Rotate(Vector3d.UnitZ), x = command.Target.Rotate(Vector3d.UnitX);
            Assert.That(Vector3d.Dot(z, nose.Normalized), Is.EqualTo(1.0).Within(1e-12), "the nose on the commanded direction");
            Vector3d square = (boom - z * Vector3d.Dot(boom, z)).Normalized;
            Assert.That(Vector3d.Dot(x, square), Is.EqualTo(1.0).Within(1e-12), "+X on the boom's part square to the nose");
        }

        static DescentSettings AlongSun(DescentSettings d) => new DescentSettings(d.HighGate, d.LowGate, d.EngagePeriapsisAltitude, d.EngageAltitude,
            d.MinimumThrustToWeight, d.DeltaVMargin, d.BrakingThrottle, d.GateArrivalTime, d.Terminal, d.Timings, d.Braking, d.RedesignationRange,
            d.RedesignationFloor, d.RealTimeBelow, d.MinimumTimeToGo, d.PdiBracketArc, 0.0);
    }
}
