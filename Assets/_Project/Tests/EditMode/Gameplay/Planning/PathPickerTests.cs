using NUnit.Framework;
using Spatium.Gameplay.Planning;
using UnityEngine;

namespace Spatium.Tests.EditMode.Gameplay.Planning
{
    /// <summary>Time-on-path picking (planning UX §3.1): the nearest drawn point within 10 px, its time interpolated along the segment.</summary>
    public sealed class PathPickerTests
    {
        // A drawn path along y = 100 px from x = 0 to 300, sampled every 100 px at uneven times (as anomaly sampling gives).
        static readonly Vector2[] Screen = { new Vector2(0, 100), new Vector2(100, 100), new Vector2(200, 100), new Vector2(300, 100) };
        static readonly double[] Times = { 1000.0, 1010.0, 1050.0, 1200.0 };

        [Test]
        public void The_time_is_interpolated_along_the_nearest_segment()
        {
            bool[] visible = { true, true, true, true };
            bool hit = PathPicker.TryPick(new Vector2(150, 106), Screen, visible, Times, 4, 10f, out double time, out float distance, out Vector2 at);

            Assert.That(hit, Is.True);
            Assert.That(time, Is.EqualTo(1030.0).Within(1e-9), "half way between 1010 s and 1050 s");
            Assert.That(distance, Is.EqualTo(6f).Within(1e-4f));
            Assert.That(at.x, Is.EqualTo(150f).Within(1e-4f));
        }

        [Test]
        public void Beyond_the_hover_distance_nothing_is_picked()
        {
            bool[] visible = { true, true, true, true };
            Assert.That(PathPicker.TryPick(new Vector2(150, 115), Screen, visible, Times, 4, 10f, out _, out float distance, out _), Is.False);
            Assert.That(distance, Is.EqualTo(15f).Within(1e-4f));
        }

        [Test]
        public void Segments_behind_the_camera_are_not_picked()
        {
            // The middle segment's far end is behind the camera: the cursor over it picks the nearest visible point instead.
            bool[] visible = { true, true, false, true };
            bool hit = PathPicker.TryPick(new Vector2(150, 100), Screen, visible, Times, 4, 60f, out double time, out _, out Vector2 at);

            Assert.That(hit, Is.True);
            Assert.That(at.x, Is.EqualTo(100f).Within(1e-4f), "clamped to the end of the first segment");
            Assert.That(time, Is.EqualTo(1010.0).Within(1e-9));
        }
    }
}
