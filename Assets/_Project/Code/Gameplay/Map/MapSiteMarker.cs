using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The target landing site on the map (planning UX §7.3 "Map: same glyphs on the Moon"): a <see cref="MapMarkerKind.Site"/> marker
    /// at the site's terrain point when the map draws in its body's frame, hidden on the body's far side. Runs after the plan layer
    /// (its markers) and before the overlay draws them.
    /// </summary>
    public sealed class MapSiteMarker : IFramePresenter
    {
        readonly IMapProjection _projection;
        readonly IMapMarkerSink _markers;
        readonly IPlanningReadModel _planning;
        readonly ILandingHudModel _landing;
        readonly IBodyFrames _frames;

        public MapSiteMarker(IMapProjection projection, IMapMarkerSink markers, IPlanningReadModel planning, ILandingHudModel landing, IBodyFrames frames)
        {
            _projection = projection;
            _markers = markers;
            _planning = planning;
            _landing = landing;
            _frames = frames;
        }

        public void Present(float frameSeconds)
        {
            PlanTarget target = _planning.Target;
            if (!_projection.MapOpen || !target.IsSite || target.Body != _projection.FrameBody)
            {
                return;
            }

            double elevation = _landing.HasSite && !double.IsNaN(_landing.Site.Elevation) ? _landing.Site.Elevation : 0.0;
            Vector3d centre = _projection.FrameBodyInRoot;
            Vector3d surface = _frames.SurfacePosition(target.Body, new GeodeticCoordinate(target.Latitude, target.Longitude, elevation), _projection.Time);
            Vector3 site = _projection.ToMap(centre + surface);
            Vector3 normal = site - _projection.ToMap(centre);
            Vector3 forward = Vector3.Cross(_projection.CameraRight, _projection.CameraUp);
            bool facing = Vector3.Dot(normal, forward) < 0f;
            bool front = _projection.ToScreen(site, out Vector2 screen);
            _markers.Add(new MapMarker(MapMarkerKind.Site, screen, front && facing && _projection.OnScreen(screen), "SITE", double.NaN, double.NaN,
                string.Empty, false, 0, _landing.HasSite ? _landing.Site.Range : double.NaN, true));
        }
    }
}
