using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using Spatium.Services.Input;
using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The map view (flight-HUD UX §3, planning UX §8): the camera about the focus, the bodies and their orbits, the vehicle,
    /// and the frame's projection (<see cref="IMapProjection"/>) the plan layer draws with. Everything is rescaled every frame
    /// around the focus so the camera always sits a fixed distance from it; all positions are computed in double precision
    /// relative to the focus before they become scene floats. It starts the frame's marker list (<see cref="IMapMarkerSink"/>);
    /// the plan layer adds the path's markers after it.
    /// </summary>
    public sealed class MapPresenter : IFramePresenter, IViewMode, IViewModeCommands, IMapReadModel, IMapProjection, IMapMarkerSink
    {
        const int OrbitSamples = 256;

        readonly MapView _view;
        readonly MapSettings _settings;
        readonly MapInputs _inputs;
        readonly IUniverseReader _universe;
        readonly ISolarSystem _system;
        readonly IMapFocus _focus;
        readonly IBodyPresentationCatalog _presentation;

        readonly List<MapMarker> _markers = new List<MapMarker>(64);
        readonly Vector3[] _linePoints = new Vector3[OrbitSamples];
        readonly Dictionary<string, Vector3d[]> _bodyOrbits = new Dictionary<string, Vector3d[]>();
        double _viewDistance = 2.5e7;
        double _targetViewDistance = 2.5e7;
        float _azimuth = 20f;
        float _elevation = 35f;
        Vector3d _focusInRoot;
        bool _viewInitialised;

        public MapPresenter(MapView view, MapSettings settings, MapInputs inputs, IUniverseReader universe,
            ISolarSystem system, IMapFocus focus, IBodyPresentationCatalog presentation)
        {
            _view = view;
            _settings = settings;
            _inputs = inputs;
            _universe = universe;
            _system = system;
            _focus = focus;
            _presentation = presentation;
        }

        public bool MapOpen { get; private set; }

        public IReadOnlyList<MapMarker> Markers => _markers;

        public string FocusName { get; private set; } = string.Empty;

        public double MetresPerPixel { get; private set; }

        public Vector2 ViewportPixels { get; private set; } = new Vector2(1920f, 1080f);

        public double Time { get; private set; }

        public BodyId FrameBody { get; private set; }

        public Vector3d FrameBodyInRoot { get; private set; }

        public double ViewDistance => _viewDistance;

        public double Scale { get; private set; }

        public float UnitsPerPixel { get; private set; }

        public Vector3 CameraRight { get; private set; } = Vector3.right;

        public Vector3 CameraUp { get; private set; } = Vector3.up;

        public void SetMapOpen(bool open)
        {
            if (MapOpen == open)
            {
                return;
            }

            MapOpen = open;
            _view.SetVisible(open);
        }

        public void SetMapViewDistance(double metres)
        {
            _targetViewDistance = _viewDistance = MathD.Clamp(metres, _settings.MinViewDistance, _settings.MaxViewDistance);
        }

        public void FocusNext() => _focus.Next();

        public void Clear() => _markers.Clear();

        public void Add(in MapMarker marker) => _markers.Add(marker);

        public Vector3 ToMap(Vector3d positionInRoot) => SceneSpace.ToScene((positionInRoot - _focusInRoot) * Scale);

        public bool ToScreen(Vector3 mapPosition, out Vector2 screen)
        {
            Vector3 s = _view.Camera.WorldToScreenPoint(mapPosition);
            screen = new Vector2(s.x, s.y);
            return s.z > 0f;
        }

        public bool OnScreen(Vector2 screen) => screen.x >= 0f && screen.x <= ViewportPixels.x && screen.y >= 0f && screen.y <= ViewportPixels.y;

        public void Present(float frameSeconds)
        {
            if (!_viewInitialised)
            {
                // The view is driven only from the frame loop, never from construction (rules §3): it starts hidden
                // unless a command opened the map before the first frame.
                _viewInitialised = true;
                _view.SetVisible(MapOpen);
            }

            _markers.Clear();
            SessionInputFrame session = _inputs.Session.Read();
            if (session.MapToggle)
            {
                SetMapOpen(!MapOpen);
            }

            if (!MapOpen)
            {
                return;
            }

            _focus.Refresh();
            if (session.FocusNext)
            {
                _focus.Next();
            }
            else if (session.FocusPrevious)
            {
                _focus.Previous();
            }

            // The frame's render time (set with the floating origin), so the map lines up with the interpolated state.
            Time = _inputs.Origin.Time;
            _focusInRoot = _focus.FocusInRoot(Time);
            FrameBody = _focus.FrameBody;
            FrameBodyInRoot = _system.PositionInRoot(FrameBody, Vector3d.Zero, Time);
            FocusName = _focus.Name;

            UpdateCamera(frameSeconds);
            Scale = _settings.CameraDistanceUnits / _viewDistance;
            // The camera's own pixel size: the screen in play, the target texture in a capture.
            ViewportPixels = new Vector2(_view.Camera.pixelWidth, _view.Camera.pixelHeight);
            double tan = System.Math.Tan(_view.Camera.fieldOfView * 0.5 * MathD.DegreesToRadians);
            MetresPerPixel = _viewDistance * 2.0 * tan / ViewportPixels.y;
            UnitsPerPixel = (float)(_settings.CameraDistanceUnits * 2.0 * tan / ViewportPixels.y);
            CameraRight = _view.Camera.transform.right;
            CameraUp = _view.Camera.transform.up;

            DrawBodies(Time);
            DrawBodyOrbits(Time);
        }

        void UpdateCamera(float frameSeconds)
        {
            CameraInputFrame input = _inputs.Camera.Read();
            _azimuth += input.OrbitDelta.x * _settings.DegreesPerPixel;
            _elevation = Mathf.Clamp(_elevation - input.OrbitDelta.y * _settings.DegreesPerPixel, -89f, 89f);
            if (input.ZoomNotches != 0f && !_inputs.PlanLayer.ConsumesWheel)
            {
                double factor = input.FastZoom ? _settings.FastZoomPerNotch : _settings.ZoomPerNotch;
                _targetViewDistance = MathD.Clamp(_targetViewDistance * System.Math.Pow(factor, -input.ZoomNotches),
                    _settings.MinViewDistance, _settings.MaxViewDistance);
            }

            if (_inputs.Planning.Read().Frame)
            {
                FrameDrawnPlan();
            }

            double blend = 1.0 - System.Math.Exp(-frameSeconds / System.Math.Max(1e-4, _settings.ZoomDampingSeconds));
            _viewDistance = System.Math.Exp(MathD.Lerp(System.Math.Log(_viewDistance), System.Math.Log(_targetViewDistance), blend));

            Quaternion rotation = Quaternion.Euler(_elevation, _azimuth, 0f);
            _view.SetCameraPose(rotation * Vector3.back * _settings.CameraDistanceUnits, rotation);
        }

        /// <summary><c>Home</c> (planning UX §8): frames the focused object's whole drawn plan, with a margin.</summary>
        void FrameDrawnPlan()
        {
            double radius = _inputs.PlanLayer.DrawnExtent + (_focusInRoot - FrameBodyInRoot).Magnitude;
            radius = System.Math.Max(radius, _system.Bodies.Get(FrameBody).Radius * 1.5);
            double tan = System.Math.Tan(_view.Camera.fieldOfView * 0.5 * MathD.DegreesToRadians);
            _targetViewDistance = MathD.Clamp(radius * _settings.FrameMargin / tan, _settings.MinViewDistance, _settings.MaxViewDistance);
        }

        void DrawBodies(double time)
        {
            IReadOnlyList<CelestialBodyDefinition> bodies = _system.Bodies.Bodies;
            bool hasVehicle = _universe.TryGetActiveVehicle(out IVehicleReader vehicle) && vehicle.Situation != Situation.Destroyed;
            _view.SetBodyCount(bodies.Count + (hasVehicle ? 1 : 0));

            for (int i = 0; i < bodies.Count; i++)
            {
                CelestialBodyDefinition body = bodies[i];
                CelestialBodyAsset look = _presentation.Get(body.Id);
                Vector3 position = ToMap(_system.PositionInRoot(body.Id, Vector3d.Zero, time));
                float diameter = Mathf.Max((float)(2.0 * body.Radius * Scale), _settings.MinBodyDiameterUnits);
                bool resolved = 2.0 * body.Radius * Scale > _settings.MinBodyDiameterUnits;
                Quaternion rotation = SceneSpace.ToScene(_system.Frames.BodyFixedToInertial(body.Id, time));
                _view.SetBody(i, position, rotation, diameter, resolved && look.MapTexture != null ? Color.white : look.MapColour,
                    resolved ? look.MapTexture : null);
                AddMarker(MapMarkerKind.Body, position, body.Name, i, body.Radius);
            }

            if (hasVehicle)
            {
                Vector3 position = ToMap(_system.PositionInRoot(vehicle.ReferenceBody, vehicle.Position, time));
                _view.SetBody(bodies.Count, position, Quaternion.identity, _settings.VehicleDiameterUnits, _settings.VehicleColour, null);
                AddMarker(MapMarkerKind.Vehicle, position, vehicle.Name, 0, double.NaN);
            }
        }

        void DrawBodyOrbits(double time)
        {
            IReadOnlyList<CelestialBodyDefinition> bodies = _system.Bodies.Bodies;
            int orbiting = 0;
            for (int i = 0; i < bodies.Count; i++)
            {
                if (!bodies[i].IsRoot)
                {
                    orbiting++;
                }
            }

            _view.SetLineCount(orbiting);
            int line = 0;
            for (int i = 0; i < bodies.Count; i++)
            {
                CelestialBodyDefinition body = bodies[i];
                if (body.IsRoot)
                {
                    continue;
                }

                Vector3d[] orbit = BodyOrbit(body);
                Vector3d parent = _system.PositionInRoot(body.Parent, Vector3d.Zero, time);
                for (int p = 0; p < OrbitSamples; p++)
                {
                    _linePoints[p] = ToMap(parent + orbit[p]);
                }

                _view.SetLine(line++, _linePoints, OrbitSamples, _settings.BodyOrbitColour, _settings.LineWidthUnits * 0.6f, true);
            }
        }

        Vector3d[] BodyOrbit(CelestialBodyDefinition body)
        {
            if (!_bodyOrbits.TryGetValue(body.Id.Value, out Vector3d[] points))
            {
                points = new Vector3d[OrbitSamples];
                for (int i = 0; i < OrbitSamples; i++)
                {
                    points[i] = _inputs.Orbits.PositionAtTrueAnomaly(body.Orbit, MathD.TwoPi * i / OrbitSamples);
                }

                _bodyOrbits[body.Id.Value] = points;
            }

            return points;
        }

        void AddMarker(MapMarkerKind kind, Vector3 mapPosition, string label, int id, double value)
        {
            bool front = ToScreen(mapPosition, out Vector2 screen);
            _markers.Add(new MapMarker(kind, screen, front && OnScreen(screen), label, double.NaN, double.NaN, string.Empty, false, id, value, false));
        }
    }
}
