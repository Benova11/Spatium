using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles;

namespace Spatium.Gameplay.Sites
{
    /// <inheritdoc cref="ILaunchPadPlacement"/>
    /// <remarks>
    /// The session's vehicle is its request's, or without one the default stock vehicle (as SpawnLaunchVehicleCommand places it). Worked
    /// out once, when first asked (the session's start: the pad's pieces are built before the vehicle).
    /// </remarks>
    public sealed class LaunchPadPlacement : ILaunchPadPlacement
    {
        readonly ILaunchFacilitySelection _facilities;
        readonly ISessionRequestSource _request;
        readonly IStockVehicles _stock;
        readonly IPartCatalog _parts;
        readonly ILaunchSite _site;
        LaunchFacilityAsset _facility;
        double _padFrameHeight;

        public LaunchPadPlacement(ILaunchFacilitySelection facilities, ISessionRequestSource request, IStockVehicles stock, IPartCatalog parts,
            ILaunchSite site)
        {
            _facilities = facilities;
            _request = request;
            _stock = stock;
            _parts = parts;
            _site = site;
        }

        public LaunchFacilityAsset Facility
        {
            get
            {
                Resolve();
                return _facility;
            }
        }

        public double PadFrameHeight
        {
            get
            {
                Resolve();
                return _padFrameHeight;
            }
        }

        public double SiteAltitude => _site.Location.Altitude;

        public double ApronAltitude => SiteAltitude + PadFrameHeight;

        void Resolve()
        {
            if (_facility != null)
            {
                return;
            }

            VehicleBlueprint vehicle = _request.CurrentSession?.Vehicle ?? _stock.Default.Blueprint;
            _facility = _facilities.For(vehicle);
            _padFrameHeight = PadFrameHeightOf(vehicle, _facility.VehiclePlaneHeight);
        }

        /// <summary>
        /// Height of the pad frame's origin above the launch site's point (the vehicle's lowest point), metres: the engines' overhang
        /// below the stack bottom, less the mount's vehicle-plane height.
        /// </summary>
        double PadFrameHeightOf(VehicleBlueprint vehicle, double vehiclePlaneHeight)
        {
            double lowest = double.MaxValue, stackBottom = double.MaxValue;
            IReadOnlyList<PartPlacement> parts = vehicle.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                PartDefinition part = _parts.Get(parts[i].PartId);
                double bottom = parts[i].Position.Z - part.Length * 0.5;
                lowest = Math.Min(lowest, bottom);
                if (!HasEngine(part))
                {
                    stackBottom = Math.Min(stackBottom, bottom);
                }
            }

            return stackBottom - lowest - vehiclePlaneHeight;
        }

        /// <summary>Engines hang below the stack bottom (into the mount's flame opening); every other part stands on it.</summary>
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
