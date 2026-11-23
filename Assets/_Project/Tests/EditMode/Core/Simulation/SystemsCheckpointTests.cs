using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Simulation
{
    /// <summary>
    /// The living vehicle's state is plain state the checkpoints copy (M6 brief §7): snapshot → advance → restore → advance gives a bit-identical
    /// universe with the systems running — the return stack in LEO, wings and antenna deploying, a hold burning RCS, the battery through an
    /// eclipse, fixed steps then rails jumps.
    /// </summary>
    public sealed class SystemsCheckpointTests
    {
        [Test]
        public void Snapshot_advance_restore_advance_is_identical_with_the_systems_active()
        {
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.EarthWithoutAir(parts);
            sim.Universe.Restore(TestBodies.GameEpoch, 0, sim.Settings.FixedStep);
            double r = TestBodies.EarthRadius + 300e3;
            VehicleState stack = sim.Spawn(TestLv9.ReturnStack(parts), new Vector3d(r, 0, 0), new Vector3d(0, System.Math.Sqrt(TestBodies.EarthMu / r), 0),
                QuaternionD.Identity, Situation.Coasting);
            sim.Universe.ActiveVehicleId = stack.Id;
            sim.Inputs.Write(stack.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, 0).WithAppendages(DeployCommand.Deploy, DeployCommand.Deploy));
            sim.Steps(50);

            var copier = new StateCopier(new StateShape());
            object[] saved = copier.CopyAll(new object[] { sim.Universe, sim.Inputs });
            ulong first = Fly(sim);
            int events = sim.Events.Systems.Count;
            copier.CopyAllInto(new object[] { sim.Universe, sim.Inputs }, saved);
            ulong second = Fly(sim);
            Assert.That(events, Is.GreaterThan(0), "the systems did something (eclipse, events)");
            Assert.That(second, Is.EqualTo(first), "bit-identical after the restore");
        }

        static ulong Fly(TestSimulation sim)
        {
            for (int i = 0; i < 3000; i++)
            {
                sim.Clock.RequestWarpRate(1);
                sim.Coordinator.Advance(sim.Settings.FixedStep);
            }

            for (int i = 0; i < 400; i++)
            {
                sim.Clock.RequestWarpRate(1000);
                sim.Coordinator.Advance(1.0 / 60);
            }

            return StateHash.Of(sim.Universe);
        }
    }
}
