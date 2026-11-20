using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Tests.EditMode.Gameplay
{
    public sealed class SceneSpaceTests
    {
        [Test]
        public void A_rotation_maps_to_the_same_rotation_in_scene_axes()
        {
            QuaternionD q = QuaternionD.AxisAngle(new Vector3d(0.3, -1.2, 0.8), 1.1);
            var v = new Vector3d(2, -5, 7);

            Vector3 rotatedThenMapped = SceneSpace.ToScene(q.Rotate(v));
            Vector3 mappedThenRotated = SceneSpace.ToScene(q) * SceneSpace.ToScene(v);

            Assert.That(Vector3.Distance(rotatedThenMapped, mappedThenRotated), Is.LessThan(1e-4f));
        }

        [Test]
        public void Core_north_is_scene_up_and_round_trips()
        {
            Assert.That(SceneSpace.ToScene(Vector3d.UnitZ), Is.EqualTo(Vector3.up));
            var q = QuaternionD.AxisAngle(new Vector3d(1, 2, 3), 0.7);
            QuaternionD back = SceneSpace.ToCore(SceneSpace.ToScene(q));
            Assert.That(Vector3d.Distance(back.Rotate(Vector3d.UnitX), q.Rotate(Vector3d.UnitX)), Is.LessThan(1e-6));
        }
    }
}
