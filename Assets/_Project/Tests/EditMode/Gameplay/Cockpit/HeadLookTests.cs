using NUnit.Framework;
using Spatium.Gameplay.Cockpit;

namespace Spatium.Tests.EditMode.Gameplay.Cockpit
{
    /// <summary>The cockpit head look (return UX §11.1): yaw ±120°, pitch −60/+70°, recentre, field of view 40–90° (default 70°), vibration ≤ 0.3°.</summary>
    public sealed class HeadLookTests
    {
        static readonly HeadLookLimits Limits = new HeadLookLimits(120f, 60f, 70f, 40f, 90f, 70f);

        [Test]
        public void The_head_stays_within_its_limits_where_the_drag_leaves_it()
        {
            var head = new HeadLook(Limits);
            head.Turn(500f, 500f);
            Assert.That(head.Yaw, Is.EqualTo(120f), "yaw clamps right");
            Assert.That(head.Pitch, Is.EqualTo(70f), "pitch clamps up");

            head.Turn(-1000f, -1000f);
            Assert.That(head.Yaw, Is.EqualTo(-120f), "yaw clamps left");
            Assert.That(head.Pitch, Is.EqualTo(-60f), "pitch clamps down");

            head.Turn(150f, 30f);
            Assert.That(head.Yaw, Is.EqualTo(30f).Within(1e-4f), "a drag back from the stop moves at once (no wind-up past it)");
            Assert.That(head.Pitch, Is.EqualTo(-30f).Within(1e-4f));
        }

        [Test]
        public void Recentre_returns_to_the_seat_forward_and_keeps_the_zoom()
        {
            var head = new HeadLook(Limits);
            head.Turn(45f, -20f);
            head.Zoom(2f, 5f);
            head.Recentre();
            Assert.That(head.Yaw, Is.EqualTo(0f));
            Assert.That(head.Pitch, Is.EqualTo(0f));
            Assert.That(head.FieldOfView, Is.EqualTo(60f), "the field of view is not a head pose");
        }

        [Test]
        public void The_wheel_zooms_within_40_to_90_degrees_from_70()
        {
            var head = new HeadLook(Limits);
            Assert.That(head.FieldOfView, Is.EqualTo(70f), "default");
            head.Zoom(20f, 5f);
            Assert.That(head.FieldOfView, Is.EqualTo(40f), "a notch towards the panel narrows, to the minimum");
            head.Zoom(-40f, 5f);
            Assert.That(head.FieldOfView, Is.EqualTo(90f), "and widens to the maximum");
        }

        [Test]
        public void The_vibration_never_exceeds_its_angle_and_is_off_with_reduce_motion()
        {
            Assert.That(HeadLook.ShakeAmplitude(1.0, 0.0, 0.3f, 4f, 35000f, false), Is.EqualTo(0f), "standing on the pad: none");
            Assert.That(HeadLook.ShakeAmplitude(0.0, double.NaN, 0.3f, 4f, 35000f, false), Is.EqualTo(0f), "coasting in vacuum: none");
            Assert.That(HeadLook.ShakeAmplitude(3.0, 17500.0, 0.3f, 4f, 35000f, false), Is.EqualTo(0.15f).Within(1e-6f), "half the full q");
            Assert.That(HeadLook.ShakeAmplitude(12.0, 90000.0, 0.3f, 4f, 35000f, false), Is.EqualTo(0.3f), "entry peak: capped");
            Assert.That(HeadLook.ShakeAmplitude(12.0, 90000.0, 0.3f, 4f, 35000f, true), Is.EqualTo(0f), "reduce motion");

            for (int i = 0; i < 2000; i++)
            {
                HeadLook.Shake(i * 0.0137, 0.3f, 9f, out float yaw, out float pitch);
                Assert.That(System.Math.Abs(yaw), Is.LessThanOrEqualTo(0.3f + 1e-6f));
                Assert.That(System.Math.Abs(pitch), Is.LessThanOrEqualTo(0.3f + 1e-6f));
            }
        }
    }
}
