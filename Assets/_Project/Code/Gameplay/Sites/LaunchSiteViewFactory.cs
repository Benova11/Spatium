using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Assets;
using Spatium.Services.Commands;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// Session start: builds the launch site under <see cref="LaunchSiteView"/>, loaded through <see cref="IAssetService"/> — the pieces of
    /// the pad set the vehicle launches from (<see cref="ILaunchPadPlacement"/>; the pad frame is lowered until the vehicle's stack bottom
    /// lands on the mount's vehicle plane), the site's shared pieces (authored in the site frame, whose origin is at sea level under the
    /// vehicle axis: the ground patch, told the pad set's apron and trench; towers, tanks, the far assembly building) and the deluge's
    /// steam cloud at the pad. Pieces with floodlights hand them to the view. Releases what it loaded when the session's scope disposes
    /// it; the instances go with the scene.
    /// </summary>
    public sealed class LaunchSiteViewFactory : IAsyncCommand, IDisposable
    {
        readonly IAssetService _assets;
        readonly ILaunchPadPlacement _placement;
        readonly LaunchFacilityLibraryAsset _library;
        readonly LaunchLookSettings _look;
        readonly LaunchSiteView _view;
        readonly List<string> _loaded = new List<string>();

        public LaunchSiteViewFactory(IAssetService assets, ILaunchPadPlacement placement, LaunchFacilityLibraryAsset library, LaunchLookSettings look,
            LaunchSiteView view)
        {
            _assets = assets;
            _placement = placement;
            _library = library;
            _look = look;
            _view = view;
        }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            LaunchFacilityAsset facility = _placement.Facility;
            // The launch site view stands at the vehicle's lowest point: the pad frame sits PadFrameHeight above it, the site frame (sea
            // level) the site's altitude below it.
            var padOffset = new Vector3(0f, (float)_placement.PadFrameHeight, 0f);
            var siteOffset = new Vector3(0f, -(float)_placement.SiteAltitude, 0f);
            for (int i = 0; i < facility.PieceAddresses.Count; i++)
            {
                Attach(await Load(facility.PieceAddresses[i], cancellationToken), padOffset);
            }

            for (int i = 0; i < _library.SitePieceAddresses.Count; i++)
            {
                GameObject piece = await Load(_library.SitePieceAddresses[i], cancellationToken);
                Attach(piece, siteOffset);
                if (piece.TryGetComponent(out SiteGroundView ground))
                {
                    ground.SetApron(facility.ApronHalfSize, facility.TrenchHalfWidth, facility.TrenchDepth, (float)_placement.ApronAltitude);
                }
            }

            if (!string.IsNullOrEmpty(_look.CloudAddress))
            {
                GameObject cloud = await Load(_look.CloudAddress, cancellationToken);
                Attach(cloud, padOffset);
                if (cloud.TryGetComponent(out LaunchCloudView view))
                {
                    view.Place(facility.ApronHalfSize, facility.TrenchHalfWidth, facility.TrenchDepth, (float)facility.VehiclePlaneHeight);
                    _view.SetCloud(view);
                }
            }
        }

        async UniTask<GameObject> Load(string address, CancellationToken cancellationToken)
        {
            // Recorded before the await: a load cancelled half-way is released too.
            _loaded.Add(address);
            GameObject prefab = await _assets.LoadAsync<GameObject>(address, cancellationToken);
            return UnityEngine.Object.Instantiate(prefab);
        }

        void Attach(GameObject piece, Vector3 offset)
        {
            _view.Attach(piece.transform, offset);
            if (piece.TryGetComponent(out FloodlightsView floodlights))
            {
                _view.AddFloodlights(floodlights);
            }

            if (piece.TryGetComponent(out SiteLampsView lamps))
            {
                _view.AddLamps(lamps);
            }

            if (piece.TryGetComponent(out SiteVegetationView vegetation))
            {
                _view.SetVegetation(vegetation);
            }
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
