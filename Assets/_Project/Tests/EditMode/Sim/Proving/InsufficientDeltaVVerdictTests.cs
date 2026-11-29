using System.Threading;
using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Proving;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Support.Sheets;

namespace Spatium.Tests.EditMode.Sim.Proving
{
    /// <summary>
    /// The early "not enough Δv" verdict (S7 T1, a real bug the autopilot spike found): powered guidance's capacity on the last stage carries the
    /// fairing to burnout, so a design whose upper stage is a few tens of m/s short until the fairing goes (it gives ~240 m/s) was refused before
    /// it went. With a jettison the ascent will still fire ahead, the capacity is now judged without that mass (as if it went at once: the bound
    /// that refuses least), so a design short only until the fairing goes flies on and one short even without it is still refused early.
    /// </summary>
    public sealed class InsufficientDeltaVVerdictTests
    {
        /// <summary>The spike's design #4 (3.7 m: 2×16+6 m, 8 boosters / 6 m upper stage): 12.09 t reached orbit with 241 m/s left, 12.27 t was refused "24 m/s short".</summary>
        [Test]
        public void A_design_short_only_until_its_fairing_goes_reaches_orbit()
        {
            SheetDesign design = new SheetDesign { Family = 37, StageCount = 2, S1Tanks = 2, S1Short = true, S1Engines = 8, Payload = 12270 };
            AscentOutcome outcome = Fly(design, AscentMission.Lv9(35, 10, 40000, 1000, 100000));
            Assert.That(outcome.Kind, Is.EqualTo(AscentOutcomeKind.ReachedOrbit), outcome.Reason);
            // The 0.18 t more than 12.09 t costs v_e·ln-ratio on the upper stage: 241 − 0.18 t × ~153 m/s per t ≈ 213 m/s left (±15).
            Assert.That(outcome.ResidualDeltaV, Is.EqualTo(213).Within(15), outcome.Reason);
        }

        /// <summary>LV-1 as a sheet (3×16 m, 9 boosters / 6 m upper stage) on its own program with 0.5 t more than its 15.35 t: refused before the fix.</summary>
        [Test]
        public void LV1_with_half_a_tonne_more_reaches_orbit_on_its_own_program()
        {
            SheetDesign design = new SheetDesign { Family = 37, StageCount = 2, S1Tanks = 3, S1Engines = 9, Payload = 15850 };
            AscentOutcome outcome = Fly(design, AscentMission.Lv1Parameters);
            Assert.That(outcome.Kind, Is.EqualTo(AscentOutcomeKind.ReachedOrbit), outcome.Reason);
        }

        /// <summary>
        /// The same design 2.23 t heavier is short whatever the fairing does (gate-4 S1): by the test above's own figures, 213 m/s − 2.23 t × ~153 m/s
        /// per t ≈ −128 m/s. The verdict must come with its shortfall while the fairing is still on and most of the upper stage unburnt — not
        /// wait for the jettison (110 km, T+≈189 s on this ascent) or for burnout (T+≈336 s). The figure counts the fairing carried until the climb
        /// reaches the jettison altitude (an estimate; the verdict itself rests on the bound "as if it went at once"): ±30 m/s.
        /// </summary>
        [Test]
        public void A_design_short_even_without_its_fairing_is_refused_with_a_shortfall_before_the_fairing_goes()
        {
            SheetDesign design = new SheetDesign { Family = 37, StageCount = 2, S1Tanks = 2, S1Short = true, S1Engines = 8, Payload = 14500 };
            AscentOutcome outcome = Fly(design, AscentMission.Lv9(35, 10, 40000, 1000, 100000));
            Assert.That(outcome.Kind, Is.EqualTo(AscentOutcomeKind.FellShort), outcome.Reason);
            Assert.That(outcome.Reason, Does.Contain(nameof(ProgramOutcome.InsufficientDeltaV)));
            Assert.That(outcome.Shortfall, Is.EqualTo(128).Within(30), outcome.Reason);
            Assert.That(outcome.FlightTime, Is.LessThan(185), "the verdict waited for the fairing to go: " + outcome.Reason);
            Assert.That(outcome.ResidualDeltaV, Is.GreaterThan(3000), "the verdict came near burnout: " + outcome.Reason);
        }

        static AscentOutcome Fly(SheetDesign design, AscentParameters program)
        {
            // On the stock parts: the bug was found, and its numbers taken, on those (these 3.7 m designs hold on them).
            FlightVehicle vehicle = TestSheets.BuildStock(design).AsDrawn;
            return new AscentRunner(TestSimulation.EarthFactory()).Fly(new AscentFlight(vehicle, TestVehicles.Cape, program, EngineOutPlan.None), CancellationToken.None);
        }
    }
}
