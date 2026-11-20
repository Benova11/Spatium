using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Assets;
using Spatium.Services.Commands;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// Session start: builds the launch pad under <see cref="LaunchSiteView"/> from the facility pieces' addresses of the pad
    /// set the vehicle launches from (<see cref="ILaunchFacilitySelection"/>), loaded through <see cref="IAssetService"/>. The launch site view sits where the
    /// launch vehicle's lowest point rests, so the pad is lowered until the vehicle's stack bottom lands on the mount's
    /// vehicle plane. Releases what it loaded when the session's scope disposes it; the instances go with the scene.
    /// </summary>
    public sealed class LaunchSiteViewFactory : IAsyncCommand, IDisposable
    {
        readonly IAssetService _assets;
        readonly ILaunchFacilitySelection _facilities;
        readonly ISessionRequestSource _request;
        readonly IStockVehicles _stock;
        readonly IPartCatalog _parts;
        readonly LaunchSiteView _view;
        readonly List<string> _loaded = new List<string>();

        public LaunchSiteViewFactory(IAssetService assets, ILaunchFacilitySelection facilities, ISessionRequestSource request, IStockVehicles stock,
            IPartCatalog parts, LaunchSiteView view)
        {
            _assets = assets;
            _facilities = facilities;
            _request = request;
            _stock = stock;
            _parts = parts;
            _view = view;
        }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            // Exactly one pad set stands on the site: the one the vehicle's base chooses (without a request, the default
            // stock vehicle stands on the pad, as SpawnLaunchVehicleCommand places it).
            VehicleBlueprint vehicle = _request.CurrentSession?.Vehicle ?? _stock.Default.Blueprint;
            LaunchFacilityAsset facility = _facilities.For(vehicle);
            var offset = new Vector3(0f, (float)PadFrameHeight(vehicle, facility.VehiclePlaneHeight), 0f);
            for (int i = 0; i < facility.PieceAddresses.Count; i++)
            {
                string address = facility.PieceAddresses[i];
                // Recorded before the await: a load cancelled half-way is released too.
                _loaded.Add(address);
                GameObject prefab = await _assets.LoadAsync<GameObject>(address, cancellationToken);
                _view.Attach(UnityEngine.Object.Instantiate(prefab).transform, offset);
            }
        }

        /// <summary>
        /// Height of the pad frame's origin below the launch site view (which stands at the vehicle's lowest point), metres:
        /// the engines' overhang below the stack bottom, less the mount's vehicle-plane height.
        /// </summary>
        double PadFrameHeight(VehicleBlueprint vehicle, double vehiclePlaneHeight)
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

        public void Dispose()
        {
            for (int i = 0; i < _loaded.Count; i++)
            {
                _assets.Release(_loaded[i]);
            }

            _loaded.Clear();
        }
    }
}
