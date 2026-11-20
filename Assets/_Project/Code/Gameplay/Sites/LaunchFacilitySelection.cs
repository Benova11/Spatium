using System;
using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Sites
{
    /// <inheritdoc cref="ILaunchFacilitySelection"/>
    /// <remarks>
    /// The base is the lowest part that is not an engine (engines hang below into the flame trench), judged by its rotated
    /// bounding cylinder (<see cref="IVehicleExtents"/>); its diameter is that of its stack node facing down once rotated
    /// (node kinds from <see cref="NodeKindTable"/>), else the part's own diameter.
    /// </remarks>
    public sealed class LaunchFacilitySelection : ILaunchFacilitySelection
    {
        /// <summary>A base this much wider than a mount still seats on it, m (node diameters are stored as floats).</summary>
        public const double DiameterTolerance = 0.01;

        /// <summary>A stack node faces down when its rotated direction is within about 25° of −Z (cos 25° ≈ 0.9).</summary>
        const double FacingDown = 0.9;

        static readonly Vector3d Up = Vector3d.UnitZ;

        readonly LaunchFacilityLibraryAsset _library;
        readonly IPartCatalog _parts;
        readonly IVehicleModuleQuery _modules;
        readonly IVehicleExtents _extents;

        public LaunchFacilitySelection(LaunchFacilityLibraryAsset library, IPartCatalog parts, IVehicleModuleQuery modules, IVehicleExtents extents)
        {
            _library = library ?? throw new ArgumentNullException(nameof(library));
            _parts = parts;
            _modules = modules;
            _extents = extents;
        }

        public LaunchFacilityAsset For(VehicleBlueprint vehicle)
        {
            IReadOnlyList<LaunchFacilityAsset> facilities = _library.Facilities;
            if (facilities.Count == 0)
            {
                throw new InvalidOperationException("The launch facility library is empty. Run Spatium/Setup/Set up project.");
            }

            double diameter = BaseDiameter(vehicle);
            LaunchFacilityAsset seats = null, widest = facilities[0];
            for (int i = 0; i < facilities.Count; i++)
            {
                LaunchFacilityAsset facility = facilities[i];
                if (facility.VehicleDiameter > widest.VehicleDiameter)
                {
                    widest = facility;
                }

                if (facility.VehicleDiameter + DiameterTolerance >= diameter && (seats == null || facility.VehicleDiameter < seats.VehicleDiameter))
                {
                    seats = facility;
                }
            }

            return seats ?? widest;
        }

        public double BaseDiameter(VehicleBlueprint vehicle)
        {
            PartPlacement lowest = null;
            PartDefinition lowestPart = null;
            double bottom = double.MaxValue;
            IReadOnlyList<PartPlacement> parts = vehicle.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                PartDefinition part = _parts.Get(parts[i].PartId);
                if (_modules.HasEngine(part))
                {
                    continue;
                }

                double partBottom = _extents.LowestPoint(parts[i], Up);
                if (partBottom < bottom)
                {
                    bottom = partBottom;
                    lowest = parts[i];
                    lowestPart = part;
                }
            }

            if (lowest == null)
            {
                return 0;
            }

            for (int n = 0; n < lowestPart.AttachNodes.Count; n++)
            {
                AttachNodeDefinition node = lowestPart.AttachNodes[n];
                if (NodeKindTable.Default.KindOf(node) == NodeKind.Stack && -Vector3d.Dot(lowest.Rotation.Rotate(node.Direction), Up) > FacingDown)
                {
                    return node.Size;
                }
            }

            return 2 * lowestPart.Radius;
        }
    }
}
