using System.Collections.Generic;
using Spatium.Core.Propulsion;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>The reference <see cref="IReferenceThrust"/>.</summary>
    public sealed class ReferenceThrust : IReferenceThrust
    {
        readonly IPartCatalog _parts;

        public ReferenceThrust(IPartCatalog parts)
        {
            _parts = parts;
        }

        public IReadOnlyList<EngineThrust> Engines(VehicleState vehicle, int activation, double pressure)
        {
            var engines = new List<EngineThrust>();
            if (activation < 0 || activation >= vehicle.Stages.Count)
            {
                return engines;
            }

            int[] stage = vehicle.Stages[activation];
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                if (System.Array.IndexOf(stage, part.InstanceId) < 0)
                {
                    continue;
                }

                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is EngineModuleDefinition engine)
                    {
                        double limit = part.Modules[m] is EngineModuleState state ? state.ThrustLimit : 1;
                        double thrust = EnginePerformance.Thrust(engine, EnginePerformance.LimitedThrottle(engine, 1, limit), pressure);
                        engines.Add(new EngineThrust(i, part.InstanceId, part.Position, part.Rotation, engine, thrust));
                    }
                }
            }

            return engines;
        }

        public void AddRecords(IReadOnlyList<EngineThrust> engines, double gimbalPitch, List<PartForceRecord> records)
        {
            for (int e = 0; e < engines.Count; e++)
            {
                EngineThrust engine = engines[e];
                var force = EnginePerformance.ThrustDirection(engine.Rotation, engine.Engine, 0, gimbalPitch) * engine.Thrust;
                records.Add(new PartForceRecord(engine.PartIndex, engine.InstanceId, PartForceSource.Thrust, force, engine.Position));
            }
        }
    }
}
