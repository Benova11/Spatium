using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IDesignVehicleBuilder"/>. The last two designs are remembered with their built vehicle: the same
    /// design value (the edited one, or the ghost preview's what-if alternating with it) returns the same
    /// <see cref="DesignVehicle"/> — its blueprint and geometry converted once — and a design with the same placements keeps
    /// the geometry version, so the read-outs' caches survive tweakable edits. Main thread only (it holds that cache).
    /// </summary>
    public sealed class DesignVehicleBuilder : IDesignVehicleBuilder
    {
        readonly IDesignBlueprintConverter _converter;
        readonly IDesignGeometry _geometry;
        readonly IPartCatalog _parts;

        readonly VehicleDesign[] _seen = new VehicleDesign[2];
        readonly DesignVehicle[] _built = new DesignVehicle[2];
        readonly int[] _versions = new int[2];
        int _nextVersion = 1, _oldest;

        public DesignVehicleBuilder(IDesignBlueprintConverter converter, IDesignGeometry geometry, IPartCatalog parts)
        {
            _converter = converter;
            _geometry = geometry;
            _parts = parts;
        }

        public DesignVehicle Build(VehicleDesign design)
        {
            for (int i = 0; i < _seen.Length; i++)
            {
                if (ReferenceEquals(_seen[i], design) && _built[i] != null)
                {
                    return _built[i];
                }
            }

            int slot = -1;
            for (int i = 0; i < _seen.Length && slot < 0; i++)
            {
                if (_seen[i] != null && DesignComparison.SameGeometry(_seen[i], design))
                {
                    slot = i;
                }
            }

            if (slot < 0)
            {
                slot = _oldest;
                _versions[slot] = _nextVersion++;
                _oldest = (_oldest + 1) % _seen.Length;
            }

            DesignGeometry geometry = _geometry.Derive(design);
            VehicleBlueprint blueprint = design.RootInstanceId >= 0 ? _converter.ToBlueprint(design) : null;
            var vehicle = new DesignVehicle(design, blueprint, geometry, _versions[slot]);
            _seen[slot] = design;
            _built[slot] = vehicle;
            return vehicle;
        }

        public VehicleState Instantiate(DesignVehicle vehicle) => BlueprintAssembly.Build(vehicle.Blueprint, _parts);
    }
}
