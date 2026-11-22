using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Builds <see cref="IWorldSiteMark"/>: the target site's terrain point (Core's site elevation, the body's frames at the floating
    /// origin's time) through the floating origin into the scene and the flight camera's projection; the leg footprint is the vehicle's
    /// widest part from its axis (its legs on a lander: the vehicle's own data), DESCENT's reach is Core's. Runs after the camera.
    /// </summary>
    public sealed class WorldSiteMarker : IFramePresenter, IWorldSiteMark
    {
        readonly IUniverseReader _universe;
        readonly ILandingHudModel _landing;
        readonly IBodyFrames _frames;
        readonly IFloatingOrigin _origin;
        readonly ICameraProjection _camera;
        readonly IPlanningReadModel _planning;
        readonly IDescentCommands _descent;

        public WorldSiteMarker(IUniverseReader universe, ILandingHudModel landing, IBodyFrames frames, IFloatingOrigin origin, ICameraProjection camera,
            IPlanningReadModel planning, IDescentCommands descent)
        {
            _universe = universe;
            _landing = landing;
            _frames = frames;
            _origin = origin;
            _camera = camera;
            _planning = planning;
            _descent = descent;
        }

        public bool Visible { get; private set; }
        public Vector2 ScreenPosition { get; private set; }
        public Vector2 ScreenSize { get; private set; }
        public float FootprintPixels { get; private set; }
        public float ReachPixels { get; private set; }
        public double Range { get; private set; }
        public bool DropLine { get; private set; }
        public Vector2 DropTop { get; private set; }

        /// <summary>UX return-and-entry §16 (review N11): the drop line from this far above the site, m …</summary>
        const double DropLineHeight = 30.0;

        /// <summary>… shown below this radar altitude, m.</summary>
        const double DropLineBelow = 2000.0;

        public void Present(float frameSeconds)
        {
            Visible = false;
            DropLine = false;
            PlanTarget target = _planning.Target;
            if (!_landing.HasSite || !target.IsSite || !_universe.TryGetActiveVehicle(out IVehicleReader vehicle) || target.Body != vehicle.ReferenceBody)
            {
                return;
            }

            double elevation = double.IsNaN(_landing.Site.Elevation) ? 0.0 : _landing.Site.Elevation;
            Vector3d site = _frames.SurfacePosition(target.Body, new GeodeticCoordinate(target.Latitude, target.Longitude, elevation), _origin.Time);
            Vector3 scene = _origin.ToScene(target.Body, site);
            if (!_camera.TryProject(scene, out Vector2 pixels, out float perMetre))
            {
                return;
            }

            Visible = true;
            ScreenPosition = pixels;
            ScreenSize = _camera.PixelSize;
            Range = _landing.Site.Range;
            FootprintPixels = (float)(FootprintRadius(vehicle) * perMetre);
            double reach = _landing.DescentPhase == ProgramPhase.DescentApproach ? _descent.ReachableRange(vehicle.Id) : 0.0;
            ReachPixels = (float)(reach * perMetre);

            if (_landing.RadarAltitude < DropLineBelow)
            {
                Vector3d above = _frames.SurfacePosition(target.Body, new GeodeticCoordinate(target.Latitude, target.Longitude, elevation + DropLineHeight), _origin.Time);
                DropLine = _camera.TryProject(_origin.ToScene(target.Body, above), out Vector2 top, out _);
                DropTop = top;
            }
        }

        /// <summary>The widest part's distance from the vehicle's axis, m: on a lander, its deployed legs' pad ring.</summary>
        static double FootprintRadius(IVehicleReader vehicle)
        {
            double radius = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                Vector3d p = vehicle.Parts[i].Position;
                radius = System.Math.Max(radius, System.Math.Sqrt(p.X * p.X + p.Y * p.Y));
            }

            return radius;
        }
    }
}
