using System;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// Authoring form of one part module. Each kind maps itself to its Core definition, so a new module kind
    /// is a new data class — no switch anywhere (rules §7). SI units; angles in degrees where named so.
    /// Kinds are stored by <c>[SerializeReference]</c>, keyed by type name, namespace and assembly: never rename or move
    /// one without a data migration.
    /// </summary>
    [Serializable]
    public abstract class PartModuleData
    {
        public abstract IPartModuleDefinition ToDefinition();
    }
}
