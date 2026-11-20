using NUnit.Framework;
using Spatium.Gameplay.Planning;

namespace Spatium.Tests.EditMode.Gameplay.Planning
{
    /// <summary>
    /// The gizmo's rate drag and steps (planning UX §3.2): rate = 1 m/s per s × (d / 24 px)³, capped at 500 m/s per s, ×0.1 with
    /// Caps Lock; a step is 1 m/s, ×10 with Alt, ×0.1 with Caps Lock.
    /// </summary>
    public sealed class GizmoRulesTests
    {
        static readonly GizmoRules Rules = new GizmoRules(1.0, 24.0, 500.0, 1.0, 10.0, 0.1);

        [Test]
        public void Rate_is_cubic_in_the_pull_and_capped()
        {
            Assert.That(Rules.Rate(24.0, false), Is.EqualTo(1.0).Within(1e-12), "d = d0: the unit rate");
            Assert.That(Rules.Rate(48.0, false), Is.EqualTo(8.0).Within(1e-12), "twice the pull: eight times the rate");
            Assert.That(Rules.Rate(12.0, false), Is.EqualTo(0.125).Within(1e-12));
            Assert.That(Rules.Rate(24.0 * 10.0, false), Is.EqualTo(500.0), "(10)³ = 1000 is capped at 500");
        }

        [Test]
        public void Rate_is_zero_pushed_inward_and_a_tenth_with_the_fine_modifier()
        {
            Assert.That(Rules.Rate(-30.0, false), Is.EqualTo(0.0));
            Assert.That(Rules.Rate(0.0, false), Is.EqualTo(0.0));
            Assert.That(Rules.Rate(48.0, true), Is.EqualTo(0.8).Within(1e-12));
            Assert.That(Rules.Rate(1000.0, true), Is.EqualTo(50.0).Within(1e-12), "the cap scales with the modifier");
        }

        [Test]
        public void Steps_take_the_coarse_and_fine_modifiers()
        {
            Assert.That(Rules.DeltaVStep(false, false), Is.EqualTo(1.0));
            Assert.That(Rules.DeltaVStep(true, false), Is.EqualTo(10.0));
            Assert.That(Rules.DeltaVStep(false, true), Is.EqualTo(0.1).Within(1e-12));
            Assert.That(Rules.Scaled(10.0, false, true), Is.EqualTo(1.0).Within(1e-12), "[ ] with Caps Lock: 1 s");
            Assert.That(Rules.Scaled(10.0, true, false), Is.EqualTo(100.0), "[ ] with Alt: 100 s");
        }
    }
}
