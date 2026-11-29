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
    /// it went. The verdict now waits until no jettison the ascent will fire is ahead.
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

        static AscentOutcome Fly(SheetDesign design, AscentParameters program)
        {
            // On the stock parts: the bug was found, and its numbers taken, on those (these 3.7 m designs hold on them).
            FlightVehicle vehicle = TestSheets.BuildStock(design).AsDrawn;
            return new AscentRunner(TestSimulation.EarthFactory()).Fly(new AscentFlight(vehicle, TestVehicles.Cape, program, EngineOutPlan.None), CancellationToken.None);
        }
    }
}
