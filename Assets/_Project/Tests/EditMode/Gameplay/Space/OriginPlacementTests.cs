using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Gameplay.Space;

namespace Spatium.Tests.EditMode.Gameplay.Space
{
    /// <summary>
    /// The floating origin's placement rule (ADR-0012): body-fixed content (smoke) must hear of every origin move relative to
    /// the rotating body — nothing while anchored, the jump on a re-anchor or on leaving the anchor, the focus's body-fixed
    /// motion while the origin rides it. Expected values are written from the geometry, not from the code's output.
    /// </summary>
    public sealed class OriginPlacementTests
    {
        const double Radius = 6.371e6;
        const double Ceiling = 80000.0;
        const double Reanchor = 3000.0;
        const double EarthRate = 7.2921159e-5; // rad/s
        const double Frame = 1.0 / 60.0;
        const double Tolerance = 1e-5; // m: double rounding at planetary radii

        static readonly BodyId Earth = new BodyId("earth");
        static readonly Vector3d Pole = new Vector3d(0, 0, 1);

        static QuaternionD BodyAt(int frame) => QuaternionD.AxisAngle(Pole, EarthRate * Frame * frame);

        /// <summary>A body-fixed point on the 28.5° parallel at the given height.</summary>
        static Vector3d Site(double height)
        {
            double lat = 28.5 * MathD.DegreesToRadians;
            return new Vector3d(System.Math.Cos(lat), 0, System.Math.Sin(lat)) * (Radius + height);
        }

        [Test]
        public void Anchored_on_the_pad_the_origin_rides_the_body_and_nothing_shifts()
        {
            var placement = new OriginPlacement(Ceiling, Reanchor);
            Vector3d pad = Site(0);
            for (int k = 0; k < 600; k++)
            {
                // The vehicle stands on the pad (body-fixed) while the body turns under the inertial frame.
                Vector3d origin = placement.Place(Earth, Radius, BodyAt(k).Rotate(pad), BodyAt(k), out Vector3d shift);
                Assert.That(Vector3d.Distance(origin, BodyAt(k).Rotate(pad)), Is.LessThan(Tolerance));
                Assert.That(shift.Magnitude, Is.LessThan(Tolerance), $"frame {k}");
            }
        }

        [Test]
        public void A_re_anchor_reports_the_jump_from_the_old_anchor_to_the_focus()
        {
            var placement = new OriginPlacement(Ceiling, Reanchor);
            Vector3d up = Site(0).Normalized;
            placement.Place(Earth, Radius, BodyAt(0).Rotate(Site(0)), BodyAt(0), out _);
            placement.Place(Earth, Radius, BodyAt(1).Rotate(Site(2900)), BodyAt(1), out Vector3d still);
            Assert.That(still.Magnitude, Is.LessThan(Tolerance), "within the re-anchor distance the anchor holds");

            Vector3d origin = placement.Place(Earth, Radius, BodyAt(2).Rotate(Site(3100)), BodyAt(2), out Vector3d shift);

            // What stood at the old anchor (the pad) now stands 3100 m below the new origin.
            Vector3d expected = BodyAt(2).Rotate(up * -3100.0);
            Assert.That(Vector3d.Distance(shift, expected), Is.LessThan(Tolerance));
            Assert.That(Vector3d.Distance(origin, BodyAt(2).Rotate(Site(3100))), Is.LessThan(Tolerance));
        }

        [Test]
        public void Leaving_the_anchor_reports_the_jump_and_then_the_focus_motion_over_the_ground_every_frame()
        {
            var placement = new OriginPlacement(Ceiling, Reanchor);
            // Anchored at 79 km, then the focus climbs past the ceiling and keeps moving over the ground.
            Vector3d anchor = Site(79000);
            placement.Place(Earth, Radius, BodyAt(0).Rotate(anchor), BodyAt(0), out _);

            var groundVelocity = new Vector3d(120.0, 1500.0, 900.0); // m/s, body-fixed
            Vector3d previous = anchor;
            for (int k = 1; k <= 30; k++)
            {
                // Body-fixed position: 2 km up (over the ceiling) plus the ground track.
                Vector3d bodyFixed = Site(81000) + groundVelocity * (Frame * k);
                Vector3d origin = placement.Place(Earth, Radius, BodyAt(k).Rotate(bodyFixed), BodyAt(k), out Vector3d shift);

                // Content fixed to the body that was at the previous origin now stands (previous − current) from the new one.
                Vector3d expected = BodyAt(k).Rotate(previous - bodyFixed);
                Assert.That(Vector3d.Distance(shift, expected), Is.LessThan(Tolerance), $"frame {k}");
                Assert.That(Vector3d.Distance(origin, BodyAt(k).Rotate(bodyFixed)), Is.LessThan(Tolerance));
                previous = bodyFixed;
            }
        }
    }
}
