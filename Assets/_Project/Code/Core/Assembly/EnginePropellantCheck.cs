using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>The reference <see cref="IEnginePropellantCheck"/>, on the flight's <see cref="IPropellantSource"/> and sections.</summary>
    public sealed class EnginePropellantCheck : IEnginePropellantCheck
    {
        readonly IPartCatalog _parts;
        readonly IVehicleTopology _topology;
        readonly IPropellantSource _propellant;

        public EnginePropellantCheck(IPartCatalog parts, IVehicleTopology topology, IPropellantSource propellant)
        {
            _parts = parts;
            _topology = topology;
            _propellant = propellant;
        }

        public List<int> EnginesWithoutPropellant(VehicleState vehicle)
        {
            var engines = new List<int>();
            int[] section = _topology.Get(vehicle).Section;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (LacksPropellant(vehicle, section[i], _parts.Get(vehicle.Parts[i].DefinitionId)))
                {
                    engines.Add(vehicle.Parts[i].InstanceId);
                }
            }

            engines.Sort();
            return engines;
        }

        bool LacksPropellant(VehicleState vehicle, int section, PartDefinition definition)
        {
            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (!(definition.Modules[m] is EngineModuleDefinition engine))
                {
                    continue;
                }

                for (int r = 0; r < engine.Propellants.Count; r++)
                {
                    if (!(_propellant.Available(vehicle, section, engine.Propellants[r].Resource) > 0))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
