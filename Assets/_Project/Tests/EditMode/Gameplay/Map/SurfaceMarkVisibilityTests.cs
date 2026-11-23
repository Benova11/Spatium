using NUnit.Framework;
using Spatium.Gameplay.Map;
using UnityEngine;

namespace Spatium.Tests.EditMode.Gameplay.Map
{
    /// <summary>
    /// The map's surface marks follow their body (UX gate B6, <see cref="SurfaceMarkVisibility"/>): drawn while the body's disc overlaps a
    /// 1920 × 1080 viewport and is at least 8 px across (radius ≥ 4 px); never for a body behind the camera, off-screen or a dot.
    /// </summary>
    public sealed class SurfaceMarkVisibilityTests
    {
        static readonly Vector2 Viewport = new Vector2(1920f, 1080f);
        const float MinRadius = 4f;

        [Test]
        public void A_body_filling_the_view_carries_its_marks()
        {
            Assert.That(SurfaceMarkVisibility.Shown(true, new Vector2(960f, 540f), 370f, Viewport, MinRadius), Is.True);
        }

        [Test]
        public void A_body_a_few_pixels_across_carries_none()
        {
            // RT 28: Earth from beyond the Moon at map scale, about 3 px across — the EI and splash labels floated away from it.
            Assert.That(SurfaceMarkVisibility.Shown(true, new Vector2(960f, 540f), 1.5f, Viewport, MinRadius), Is.False);
            Assert.That(SurfaceMarkVisibility.Shown(true, new Vector2(960f, 540f), 4f, Viewport, MinRadius), Is.True, "exactly 8 px across is shown");
        }

        [Test]
        public void A_body_off_screen_or_behind_the_camera_carries_none_but_one_whose_limb_reaches_in_does()
        {
            Assert.That(SurfaceMarkVisibility.Shown(true, new Vector2(-500f, 540f), 400f, Viewport, MinRadius), Is.False, "wholly left of the view");
            Assert.That(SurfaceMarkVisibility.Shown(true, new Vector2(-300f, 540f), 400f, Viewport, MinRadius), Is.True, "its limb 100 px into the view");
            Assert.That(SurfaceMarkVisibility.Shown(true, new Vector2(960f, 1600f), 400f, Viewport, MinRadius), Is.False, "wholly above the view");
            Assert.That(SurfaceMarkVisibility.Shown(false, new Vector2(960f, 540f), 400f, Viewport, MinRadius), Is.False, "behind the camera");
        }
    }
}
