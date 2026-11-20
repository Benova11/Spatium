using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// A design made ready for the flight's services (<see cref="IDesignVehicleBuilder"/>): its blueprint (null when the hall
    /// has no root), its geometry, and a geometry version that changes only when placements change (the read-outs' caches
    /// key on it).
    /// </summary>
    public sealed class DesignVehicle
    {
        public DesignVehicle(VehicleDesign design, VehicleBlueprint blueprint, DesignGeometry geometry, int geometryVersion)
        {
            Design = design;
            Blueprint = blueprint;
            Geometry = geometry;
            GeometryVersion = geometryVersion;
        }

        public VehicleDesign Design { get; }
        /// <summary>The connected vehicle as a blueprint; null without a root.</summary>
        public VehicleBlueprint Blueprint { get; }
        public DesignGeometry Geometry { get; }
        /// <summary>Changes whenever the placements change.</summary>
        public int GeometryVersion { get; }
        public bool HasVehicle => Blueprint != null && Blueprint.Parts.Count > 0;
    }
}
