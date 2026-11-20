using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IDesignVehicleBuilder"/>. Geometry versions are remembered for the last two geometries, so
    /// the ghost preview's what-if designs alternating with the edited one do not invalidate the read-outs' caches.
    /// </summary>
    public sealed class DesignVehicleBuilder : IDesignVehicleBuilder
    {
        readonly IDesignBlueprintConverter _converter;
        readonly IDesignGeometry _geometry;
        readonly IPartCatalog _parts;

        readonly VehicleDesign[] _seen = new VehicleDesign[2];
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
            int version = -1;
            for (int i = 0; i < _seen.Length && version < 0; i++)
            {
                if (_seen[i] != null && DesignComparison.SameGeometry(_seen[i], design))
                {
                    _seen[i] = design;
                    version = _versions[i];
                }
            }

            if (version < 0)
            {
                version = _nextVersion++;
                _seen[_oldest] = design;
                _versions[_oldest] = version;
                _oldest = (_oldest + 1) % _seen.Length;
            }

            DesignGeometry geometry = _geometry.Derive(design);
            VehicleBlueprint blueprint = design.RootInstanceId >= 0 ? _converter.ToBlueprint(design) : null;
            return new DesignVehicle(design, blueprint, geometry, version);
        }

        public VehicleState Instantiate(DesignVehicle vehicle) => BlueprintAssembly.Build(vehicle.Blueprint, _parts);
    }
}
