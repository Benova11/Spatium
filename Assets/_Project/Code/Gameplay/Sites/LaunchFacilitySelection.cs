using System;
using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Sites
{
    /// <inheritdoc cref="ILaunchFacilitySelection"/>
    public sealed class LaunchFacilitySelection : ILaunchFacilitySelection
    {
        /// <summary>A base this much wider than a mount still seats on it, m (node diameters are stored as floats).</summary>
        public const double DiameterTolerance = 0.01;

        /// <summary>The stack node a vehicle's base stands on.</summary>
        const string BottomNode = "stack_bottom";

        readonly LaunchFacilityLibraryAsset _library;
        readonly IPartCatalog _parts;

        public LaunchFacilitySelection(LaunchFacilityLibraryAsset library, IPartCatalog parts)
        {
            _library = library ?? throw new ArgumentNullException(nameof(library));
            _parts = parts;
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
            PartDefinition lowest = null;
            double bottom = double.MaxValue;
            IReadOnlyList<PartPlacement> parts = vehicle.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                PartDefinition part = _parts.Get(parts[i].PartId);
                double partBottom = parts[i].Position.Z - part.Length * 0.5;
                if (partBottom < bottom && !HasEngine(part))
                {
                    bottom = partBottom;
                    lowest = part;
                }
            }

            if (lowest == null)
            {
                return 0;
            }

            return lowest.TryGetAttachNode(BottomNode, out AttachNodeDefinition node) ? node.Size : 2 * lowest.Radius;
        }

        static bool HasEngine(PartDefinition part)
        {
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is EngineModuleDefinition)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
