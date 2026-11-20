using Spatium.Core.Gravity;
using Spatium.Core.Atmosphere;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Structure
{
    /// <summary>
    /// Test data for the structural model: a stack of three solid cylinders (r 1 m, L 2 m) of 1, 2 and 3 t hanging down
    /// −Z from the top one (the root) — centres at z = 0, −2, −4, joints at z = −1 and −3 — in free space, with joint limits
    /// given per part (strong unless a test weakens one).
    /// </summary>
    public static class StructureTestStack
    {
        public const double Radius = 1.0, Length = 2.0;
        public static readonly double[] Masses = { 1000, 2000, 3000 };
        public static readonly double[] Centres = { 0, -2, -4 };
        public static readonly double[] Joints = { double.NaN, -1, -3 };

        public static StructuralLimits Strong => new StructuralLimits(1e12, 1e12, 1e12, 1e12, 1e12);

        public static double TotalMass => Masses[0] + Masses[1] + Masses[2];

        public static double CentreOfMass => (Masses[0] * Centres[0] + Masses[1] * Centres[1] + Masses[2] * Centres[2]) / TotalMass;

        /// <summary>A free-space simulation whose catalog holds the three cylinders, the bottom one with <paramref name="bottomLimits"/>.</summary>
        public static TestSimulation NewSim(StructuralLimits bottomLimits = null) =>
            new TestSimulation(new PointMassGravity(0), new VacuumAtmosphere(), new VacuumAmbient(), new NoTerrain(), new PartCatalog(new[]
            {
                Cylinder("c1", Masses[0], Strong),
                Cylinder("c2", Masses[1], Strong),
                Cylinder("c3", Masses[2], bottomLimits ?? Strong),
            }));

        /// <summary>The stack; stages: [c3], [c1, c3], [c2] (ids 0, 1, 2 for c1, c2, c3).</summary>
        public static VehicleBlueprint Blueprint() => new VehicleBlueprint("Stack", new[]
        {
            TestParts.Root(0, "c1"),
            TestParts.Below(1, "c2", 0, Centres[1]),
            TestParts.Below(2, "c3", 1, Centres[2]),
        }, new[]
        {
            new BlueprintStage(new[] { 2 }),
            new BlueprintStage(new[] { 0, 2 }),
            new BlueprintStage(new[] { 1 }),
        });

        public static VehicleState Spawn(TestSimulation sim, Situation situation) =>
            sim.Spawn(Blueprint(), new Vector3d(1000, 2000, 3000), new Vector3d(10, 20, 30), QuaternionD.Identity, situation);

        /// <summary>The step a test evaluates in (the records it adds carry its index).</summary>
        public static StepContext Step(TestSimulation sim) => new StepContext(sim.Universe.Time, sim.Settings.FixedStep, sim.Universe.StepCount);

        /// <summary>Adds an external force on part <paramref name="index"/> at <paramref name="point"/> (vehicle frame = BCI axes: identity attitude) to the step's records and totals.</summary>
        public static void Push(VehicleState vehicle, in StepContext step, int index, Vector3d force, Vector3d point, Vector3d centreOfMass)
        {
            vehicle.Forces.Parts.Add(step.StepIndex, new PartForceRecord(index, vehicle.Parts[index].InstanceId, PartForceSource.Thrust, force, point));
            vehicle.Forces.Force += force;
            vehicle.Forces.Torque += Vector3d.Cross(point - centreOfMass, force);
        }

        static PartDefinition Cylinder(string id, double mass, StructuralLimits limits) =>
            new PartDefinition(id, id, mass, Radius, Length, Vector3d.Zero, TestParts.StackNodes(0.5 * Length), null, null, limits);
    }
}
