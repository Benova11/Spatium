using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.VehicleSystems
{
    /// <summary>
    /// A one-part test vehicle carrying the modules a systems test needs ("box", 1,000 kg, a 1 m cylinder), flown in the real Earth–Moon–Sun
    /// world without air (<see cref="TestSimulation.EarthWithoutAir(PartCatalog)"/>), and circular orbits to put it on.
    /// </summary>
    public sealed class SystemsRig
    {
        public const string Box = "box";

        public SystemsRig(params IPartModuleDefinition[] modules)
        {
            var parts = new List<PartDefinition>(TestLv9.Catalog().Parts)
            {
                new PartDefinition(Box, Box, 1000, 0.5, 1.0, Vector3d.Zero, new AttachNodeDefinition[0], modules),
            };
            Parts = new PartCatalog(parts);
            Sim = TestSimulation.EarthWithoutAir(Parts);
            Sim.Universe.Restore(TestBodies.GameEpoch, 0, Sim.Settings.FixedStep);
        }

        public PartCatalog Parts { get; }
        public TestSimulation Sim { get; }

        public static VehicleBlueprint Blueprint() =>
            new VehicleBlueprint("box", new[] { new PartPlacement(1, Box, -1, "", "", Vector3d.Zero, QuaternionD.Identity) }, new BlueprintStage[0]);

        /// <summary>The box on a circular orbit of <paramref name="radius"/> about the Earth in the plane spanned by <paramref name="along"/> and <paramref name="across"/>.</summary>
        public VehicleState Orbit(double radius, Vector3d along, Vector3d across, QuaternionD attitude)
        {
            double speed = System.Math.Sqrt(TestBodies.EarthMu / radius);
            VehicleState v = Sim.Spawn(Blueprint(), along.Normalized * radius, across.Normalized * speed, attitude, Situation.Coasting);
            Sim.Universe.ActiveVehicleId = v.Id;
            return v;
        }

        /// <summary>The unit vector from the Earth to the Sun at <paramref name="time"/> (inertial axes).</summary>
        public Vector3d SunFromEarth(double time) => Sim.Ephemeris.StateRelativeTo(TestBodies.Sun, TestBodies.Earth, time).Position.Normalized;

        public T Module<T>(VehicleState vehicle) where T : class, IPartModuleState
        {
            foreach (IPartModuleState m in vehicle.Parts[0].Modules)
            {
                if (m is T found)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>The bank's energy, J.</summary>
        public double Energy(VehicleState vehicle) => Module<BatteryModuleState>(vehicle).Energy;
    }
}
