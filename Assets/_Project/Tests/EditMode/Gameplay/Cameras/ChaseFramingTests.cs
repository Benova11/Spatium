using NUnit.Framework;
using Spatium.Gameplay.Cameras;

namespace Spatium.Tests.EditMode.Gameplay.Cameras
{
    /// <summary>
    /// The chase framing rule (UX gate N5, <see cref="ChaseFraming"/>) against hand-worked values: the vehicle ≥ 80 px tall on a 1080 px
    /// view, and the limb kept in the frame's middle band while the body is near.
    /// </summary>
    public sealed class ChaseFramingTests
    {
        const double Fov = 60.0, Height = 1080.0, MinPixels = 80.0, Band = 0.5, MaxDepression = 40.0;

        [Test]
        public void The_farthest_distance_puts_the_vehicle_at_exactly_the_minimum_pixel_height()
        {
            // d = H·e / (2·min·tan 30°) = 1080 · 10 / (160 · 0.57735) = 116.91 m for a 10 m reach.
            double d = ChaseFraming.MaxDistance(10.0, Height, Fov, MinPixels);
            Assert.That(d, Is.EqualTo(116.91).Within(0.01));
            Assert.That(ChaseFraming.PixelHeight(10.0, Height, Fov, d), Is.EqualTo(MinPixels).Within(1e-9));
            Assert.That(ChaseFraming.PixelHeight(10.0, Height, Fov, 480.0), Is.LessThan(MinPixels), "the 480 m scripted chase on the spacecraft was a smudge");
        }

        [Test]
        public void Nothing_to_measure_leaves_the_distance_unbounded()
        {
            Assert.That(ChaseFraming.MaxDistance(0.0, Height, Fov, MinPixels), Is.EqualTo(double.PositiveInfinity));
            Assert.That(ChaseFraming.MaxDistance(10.0, 0.0, Fov, MinPixels), Is.EqualTo(double.PositiveInfinity));
        }

        [Test]
        public void The_limb_depression_is_acos_of_the_radius_ratio()
        {
            // A 200 km orbit about a 6 371 km Earth: acos(6371 / 6571) = 14.17°; on the ground 0°.
            Assert.That(ChaseFraming.LimbDepressionDegrees(6371e3, 6571e3), Is.EqualTo(14.17).Within(0.01));
            Assert.That(ChaseFraming.LimbDepressionDegrees(6371e3, 6371e3), Is.EqualTo(0.0).Within(1e-9));
            Assert.That(double.IsNaN(ChaseFraming.LimbDepressionDegrees(6371e3, 6000e3)), Is.True, "below the surface");
        }

        [Test]
        public void The_elevation_is_clamped_so_the_limb_stays_in_the_middle_band()
        {
            // δ = 14.17°, band 0.5 × 30° = ±15°: elevations from −0.83° to 29.17° keep the limb within half the half-height of the centre.
            const double limb = 14.17;
            Assert.That(ChaseFraming.Elevation(8.0, limb, Fov, Band, MaxDepression), Is.EqualTo(8.0), "already framed: the player's elevation kept");
            Assert.That(ChaseFraming.Elevation(-20.0, limb, Fov, Band, MaxDepression), Is.EqualTo(-0.83).Within(1e-9), "looking up: the limb would leave the bottom");
            Assert.That(ChaseFraming.Elevation(60.0, limb, Fov, Band, MaxDepression), Is.EqualTo(29.17).Within(1e-9), "looking down: the limb would leave the top");
        }

        [Test]
        public void Far_from_the_body_or_without_one_the_elevation_is_left_alone()
        {
            Assert.That(ChaseFraming.Elevation(-20.0, 80.0, Fov, Band, MaxDepression), Is.EqualTo(-20.0), "in deep space the limb is not looked for");
            Assert.That(ChaseFraming.Elevation(-20.0, double.NaN, Fov, Band, MaxDepression), Is.EqualTo(-20.0));
        }
    }
}
