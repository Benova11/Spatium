using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Gameplay.Terrain;

namespace Spatium.Tests.EditMode.Gameplay.Terrain
{
    /// <summary>The rock scatter's refresh rule (gate-4 must-fix, Sprint 4 T7b): rocks hidden and shown again at the same place are gathered again.</summary>
    public sealed class RockGatherTests
    {
        [Test]
        public void Rocks_are_gathered_on_moving_past_the_refresh_and_again_after_being_hidden()
        {
            var moon = new BodyId("moon");
            var gather = new RockGather();
            var here = new Vector3d(1.7374e6, 0, 0);
            Assert.That(gather.Due(moon, here, 1.0), Is.True, "nothing gathered yet");

            gather.Gathered(moon, here);
            Assert.That(gather.Due(moon, here + new Vector3d(0, 0.5, 0), 1.0), Is.False, "within the refresh distance");
            Assert.That(gather.Due(moon, here + new Vector3d(0, 1.5, 0), 1.0), Is.True, "past it");

            gather.Hidden();
            Assert.That(gather.Due(moon, here, 1.0), Is.True, "hidden and back at the same place: gathered again");
        }
    }
}
