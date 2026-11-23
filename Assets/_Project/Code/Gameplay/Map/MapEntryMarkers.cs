using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The return on the map (UX return-and-entry §7.3): when the map draws in the frame of the body the plan enters, the entry-interface
    /// marker on the path (<c>EI −6.38 deg in 3d 02h</c>), the splash marker on the ground point it names on the drawn (rotating) body (<c>Splash 27.3 N 141.2 W ocean</c>; land in caution), the footprint from its near end to its far end (dashed) and the ground
    /// track from the interface to the splash (accent). All reprojected every frame, and drawn only while the body's disc is on screen and
    /// at least <see cref="MapSettings.MinMarkedBodyPixels"/> across (gate B6). Runs after the plan layer (it appends to its lines) and
    /// before the overlay.
    /// </summary>
    public sealed class MapEntryMarkers : IFramePresenter
    {
        const int TrackPoints = 24;

        readonly MapView _view;
        readonly MapSettings _settings;
        readonly IMapProjection _projection;
        readonly IMapMarkerSink _markers;
        readonly IReturnPlanModel _return;
        readonly IBodyFrames _frames;
        readonly Vector3[] _points = new Vector3[TrackPoints];

        public MapEntryMarkers(MapView view, MapSettings settings, IMapProjection projection, IMapMarkerSink markers, IReturnPlanModel returnPlan,
            IBodyFrames frames)
        {
            _view = view;
            _settings = settings;
            _projection = projection;
            _markers = markers;
            _return = returnPlan;
            _frames = frames;
        }

        public void Present(float frameSeconds)
        {
            EntryPrediction entry = _return.PlanEntry;
            if (!_projection.MapOpen || !entry.HasEntry || entry.Body != _projection.FrameBody)
            {
                return;
            }

            Vector3d centre = _projection.FrameBodyInRoot;
            double now = _projection.Time;
            if (!BodyShown(centre, entry.InterfaceState.Position.Magnitude - entry.InterfaceAltitude))
            {
                return;
            }

            Vector3 ei = _projection.ToMap(centre + entry.InterfaceState.Position);
            bool front = _projection.ToScreen(ei, out Vector2 screen);
            _markers.Add(new MapMarker(MapMarkerKind.EntryInterface, screen, front && _projection.OnScreen(screen), "EI", entry.InterfaceAltitude,
                entry.InterfaceTime - now, _return.BodyName(entry), true, (int)entry.Fit, entry.FlightPathAngle, false));
            if (!entry.HasLandingPoint)
            {
                return;
            }

            // On the drawn body (rotated to the map's time): the marker sits on the ground it names, so `ocean` reads over the ocean.
            double t = entry.LandingTime;
            Vector3 splash = Surface(centre, entry.LandingPoint, now);
            Vector3 normal = splash - _projection.ToMap(centre);
            bool facing = Vector3.Dot(normal, Vector3.Cross(_projection.CameraRight, _projection.CameraUp)) < 0f;
            front = _projection.ToScreen(splash, out screen);
            _markers.Add(new MapMarker(MapMarkerKind.Splash, screen, front && facing && _projection.OnScreen(screen), "Splash", double.NaN, t - now,
                _return.BodyName(entry), true, (int)entry.LandingKind, entry.LandingPoint.Latitude, entry.LandingKind == SurfaceKind.Land, 0,
                entry.LandingPoint.Longitude));

            // The footprint (dashed, near end to far end) and the ground track (interface point to the splash), on the body at landing time.
            int count = 0;
            _points[count++] = Surface(centre, entry.FootprintShort, now);
            _points[count++] = Surface(centre, entry.FootprintLong, now);
            AddLine(count, _settings.PlannedColour, MapLinePattern.LongDash, _settings.LongDash);
            double angle = GreatCircle.Angle(entry.InterfacePoint, entry.LandingPoint);
            count = 0;
            for (int i = 0; i < TrackPoints; i++)
            {
                double f = i / (double)(TrackPoints - 1);
                GeodeticCoordinate along = GreatCircle.Destination(entry.InterfacePoint, entry.Heading, angle * f);
                _points[count++] = Surface(centre, along, now);
            }

            AddLine(count, _settings.VehicleOrbitColour, MapLinePattern.Solid, Vector2.zero);
        }

        /// <summary>
        /// UX gate B6: the body's disc as projected this frame (centre and a rim point along the camera's up) — the marks are drawn only
        /// while it reaches into the viewport and is at least the minimum size (<see cref="SurfaceMarkVisibility"/>).
        /// </summary>
        bool BodyShown(Vector3d centre, double bodyRadius)
        {
            Vector3 middle = _projection.ToMap(centre);
            bool front = _projection.ToScreen(middle, out Vector2 at);
            _projection.ToScreen(middle + _projection.CameraUp * (float)(bodyRadius * _projection.Scale), out Vector2 rim);
            return SurfaceMarkVisibility.Shown(front, at, (rim - at).magnitude, _projection.ViewportPixels, 0.5f * _settings.MinMarkedBodyPixels);
        }

        Vector3 Surface(Vector3d centre, GeodeticCoordinate where, double time) =>
            _projection.ToMap(centre + _frames.SurfacePosition(_projection.FrameBody, new GeodeticCoordinate(where.Latitude, where.Longitude, 0), time));

        void AddLine(int count, Color colour, MapLinePattern pattern, Vector2 dash)
        {
            int index = _view.PatternLineCount;
            _view.SetPatternLineCount(index + 1);
            _view.SetPatternLine(index, _points, count, colour, _settings.LineWidthUnits * _settings.ThinWidthFraction, false, pattern,
                (dash.x + dash.y) * _projection.UnitsPerPixel);
        }
    }
}
