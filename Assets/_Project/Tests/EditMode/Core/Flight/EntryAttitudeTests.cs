using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Aerodynamics;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// The entry attitude mode (M5 brief §C): in a steady hypersonic flow the capsule trims by its own stability, and a bank command
    /// rolls the lift vector about the air-relative velocity to the commanded angle while the angle of attack stays at trim — the
    /// controller never pulls it off trim.
    /// </summary>
    public sealed class EntryAttitudeTests
    {
        const double Deg = MathD.DegreesToRadians;

        /// <summary>
        /// The as-built capsule at 60 km, 7 km/s (the flat, weightless exponential world: the flow nearly steady), shield into the flow:
        /// lift up, it settles at the closed-form trim; commanded to 60° right, within 30 s its bank is 60° ± 2° and α is still the trim
        /// ± 0.5° (and never more than 2° off it while rolling).
        /// </summary>
        [Test]
        public void A_bank_command_rolls_the_lift_and_keeps_the_trim()
        {
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation sim = EntryTestWorld.Create(parts);
            var velocity = new Vector3d(7000, 0, 0);
            QuaternionD attitude = QuaternionD.FromBasis(new Vector3d(0, -1, 0), Vector3d.UnitZ, -velocity.Normalized);
            VehicleState capsule = sim.Spawn(TestLv9.CapsuleStack(parts), new Vector3d(0, 0, EntryTestWorld.Radius + 60_000), velocity, attitude, Situation.Flying);
            double trim = CapsuleTrimTests.ClosedFormTrim(parts);
            var command = new ControlInput(0, 0, 0, 0, AttitudeMode.Entry, Vector3d.Zero, 0);

            sim.Inputs.Write(capsule.Id, command.WithBank(0));
            sim.Steps(1000);
            sim.EntryReadouts.TryGet(capsule.Id, out EntryReadout settled);
            TestContext.WriteLine($"lift up: α {settled.AngleOfAttack / Deg:F3}° (trim {trim / Deg:F3}°), bank {settled.Bank / Deg:F2}°");
            Assert.That(settled.AngleOfAttack, Is.EqualTo(trim).Within(0.5 * Deg), "trimmed");
            Assert.That(settled.Bank, Is.EqualTo(0).Within(2 * Deg), "lift up");

            sim.Inputs.Write(capsule.Id, command.WithBank(60 * Deg));
            double worst = 0;
            for (int i = 0; i < 1500; i++)
            {
                sim.Steps(1);
                sim.EntryReadouts.TryGet(capsule.Id, out EntryReadout rolling);
                worst = System.Math.Max(worst, System.Math.Abs(rolling.AngleOfAttack - trim));
            }

            sim.EntryReadouts.TryGet(capsule.Id, out EntryReadout banked);
            TestContext.WriteLine($"banked: α {banked.AngleOfAttack / Deg:F3}°, bank {banked.Bank / Deg:F2}° (command 60°), worst α excursion {worst / Deg:F2}°");
            Assert.That(banked.Bank, Is.EqualTo(60 * Deg).Within(2 * Deg), "bank");
            Assert.That(banked.AngleOfAttack, Is.EqualTo(trim).Within(0.5 * Deg), "still at trim");
            Assert.That(worst, Is.LessThan(2 * Deg), "never pulled far off trim");
        }
    }
}
