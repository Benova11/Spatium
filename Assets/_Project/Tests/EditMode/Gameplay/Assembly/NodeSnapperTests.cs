using NUnit.Framework;
using Spatium.Gameplay.Assembly;
using UnityEngine;

namespace Spatium.Tests.EditMode.Gameplay.Assembly
{
    /// <summary>
    /// The snap rule (UX §4.1): the nearest compatible free node within 24 px of the pointer wins; a nearer incompatible node
    /// never takes the snap but is reported when nothing compatible is in reach; nodes behind the camera never count.
    /// </summary>
    public sealed class NodeSnapperTests
    {
        static readonly Vector2 Pointer = new Vector2(500f, 300f);
        const float Radius = 24f;

        [Test]
        public void The_nearest_compatible_node_in_reach_wins_over_a_nearer_incompatible_one()
        {
            SnapCandidate[] nodes =
            {
                new SnapCandidate(Pointer + new Vector2(20f, 0f), true, true),   // compatible, 20 px
                new SnapCandidate(Pointer + new Vector2(3f, 4f), true, false),   // incompatible, 5 px
                new SnapCandidate(Pointer + new Vector2(0f, -12f), true, true),  // compatible, 12 px: nearest compatible
                new SnapCandidate(Pointer + new Vector2(30f, 0f), true, true),   // out of reach
            };

            SnapChoice choice = NodeSnapper.Choose(nodes, Pointer, Radius);

            Assert.That(choice.Snapped, Is.EqualTo(2));
            Assert.That(choice.Incompatible, Is.EqualTo(-1));
        }

        [Test]
        public void With_no_compatible_node_in_reach_the_nearest_incompatible_one_is_reported_and_nothing_snaps()
        {
            SnapCandidate[] nodes =
            {
                new SnapCandidate(Pointer + new Vector2(25f, 0f), true, true),   // compatible but 25 px away
                new SnapCandidate(Pointer + new Vector2(0f, 10f), true, false),  // incompatible, 10 px
                new SnapCandidate(Pointer + new Vector2(0f, 6f), true, false),   // incompatible, 6 px: reported
            };

            SnapChoice choice = NodeSnapper.Choose(nodes, Pointer, Radius);

            Assert.That(choice.Snapped, Is.EqualTo(-1));
            Assert.That(choice.Incompatible, Is.EqualTo(2));
        }

        [Test]
        public void A_node_behind_the_camera_never_snaps_even_when_it_projects_under_the_pointer()
        {
            SnapCandidate[] nodes =
            {
                new SnapCandidate(Pointer, false, true),
                new SnapCandidate(Pointer + new Vector2(0f, 23f), true, true),
            };

            Assert.That(NodeSnapper.Choose(nodes, Pointer, Radius).Snapped, Is.EqualTo(1));
        }
    }
}
