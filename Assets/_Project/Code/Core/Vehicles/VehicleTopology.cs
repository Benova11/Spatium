namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Builds parent indices and sections. A section boundary is an unfired decoupler: between a
    /// <see cref="DecouplerSide.Child"/> decoupler and its parent, or between a <see cref="DecouplerSide.Parent"/>
    /// decoupler and its children. Engines draw from every tank in their own section (spec §5).
    /// </summary>
    public sealed class VehicleTopology : IVehicleTopology
    {
        readonly IPartCatalog _parts;

        public VehicleTopology(IPartCatalog parts)
        {
            _parts = parts;
        }

        public VehicleTopologyCache Get(VehicleState vehicle)
        {
            VehicleTopologyCache cache = vehicle.Topology;
            if (!cache.Valid || cache.ParentIndex.Length != vehicle.Parts.Count)
            {
                Rebuild(vehicle, cache);
            }

            return cache;
        }

        void Rebuild(VehicleState vehicle, VehicleTopologyCache cache)
        {
            int n = vehicle.Parts.Count;
            var parent = new int[n];
            var section = new int[n];
            int sections = 0;
            for (int i = 0; i < n; i++)
            {
                // Parents come first, so the parent's index and section are already known.
                parent[i] = vehicle.IndexOfPart(vehicle.Parts[i].ParentInstanceId);
                int p = parent[i];
                if (p < 0 || IsBoundary(vehicle.Parts[i], DecouplerSide.Child) || IsBoundary(vehicle.Parts[p], DecouplerSide.Parent))
                {
                    section[i] = sections++;
                }
                else
                {
                    section[i] = section[p];
                }
            }

            cache.ParentIndex = parent;
            cache.Section = section;
            cache.Valid = true;
        }

        /// <summary>True if the part carries an unfired decoupler that cuts on <paramref name="cutSide"/>.</summary>
        bool IsBoundary(PartState part, DecouplerSide cutSide)
        {
            PartDefinition definition = _parts.Get(part.DefinitionId);
            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is DecouplerModuleDefinition decoupler
                    && decoupler.StaysWith == cutSide
                    && part.Modules[m] is DecouplerModuleState state
                    && !state.Fired)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
