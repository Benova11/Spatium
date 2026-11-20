using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Vehicles
{
    public sealed class VehicleReaderTests
    {
        [Test]
        public void A_vehicle_rebuilt_from_its_saved_fields_reads_its_mass_and_reference_point_before_any_step()
        {
            // Simulates a load: a new VehicleState from the plain (saved) fields only — no derived caches — added to the
            // universe and read at once through the reader, before any phase has run.
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState original = sim.Spawn(TestParts.TwoStage(), new Vector3d(10, 20, 30), new Vector3d(1, 2, 3),
                QuaternionD.AxisAngle(new Vector3d(1, 1, 0).Normalized, 0.7), Situation.Flying);
            ((TankModuleState)original.Parts[original.IndexOfPart(TestParts.TankS1)].Modules[0]).Amount = 5000;
            original.InvalidateMass();
            IVehicleReader before = sim.Reader(original);
            double mass = before.Mass;
            Vector3d reference = before.ReferencePosition;
            Vector3d centre = before.CentreOfMass;

            VehicleState loaded = CopySavedFields(original, sim.Universe.AllocateVehicleId());
            sim.Universe.Vehicles.Add(loaded);
            IVehicleReader after = sim.Reader(loaded);

            Assert.That(after.Mass, Is.EqualTo(mass).Within(1e-9));
            Assert.That(Vector3d.Distance(after.CentreOfMass, centre), Is.LessThan(1e-9));
            Assert.That(Vector3d.Distance(after.ReferencePosition, reference), Is.LessThan(1e-9));
            Assert.That(mass, Is.GreaterThan(0));
        }

        static VehicleState CopySavedFields(VehicleState source, VehicleId id)
        {
            var copy = new VehicleState
            {
                Id = id,
                Name = source.Name,
                ReferenceBody = source.ReferenceBody,
                Position = source.Position,
                Velocity = source.Velocity,
                Attitude = source.Attitude,
                AngularVelocity = source.AngularVelocity,
                Situation = source.Situation,
                CurrentStage = source.CurrentStage,
                Stages = new List<int[]>(source.Stages),
                SurfaceAnchor = source.SurfaceAnchor,
                PreviousReferencePosition = source.PreviousReferencePosition,
                PreviousAttitude = source.PreviousAttitude,
            };
            copy.Commands.LastStageRequestCount = source.Commands.LastStageRequestCount;
            foreach (PartState part in source.Parts)
            {
                var clone = new PartState
                {
                    InstanceId = part.InstanceId,
                    DefinitionId = part.DefinitionId,
                    ParentInstanceId = part.ParentInstanceId,
                    AttachNodeId = part.AttachNodeId,
                    ParentAttachNodeId = part.ParentAttachNodeId,
                    Position = part.Position,
                    Rotation = part.Rotation,
                };
                foreach (IPartModuleState module in part.Modules)
                {
                    clone.Modules.Add(module is TankModuleState tank ? new TankModuleState(tank.Amount) : module);
                }

                copy.Parts.Add(clone);
            }

            return copy;
        }
    }
}
