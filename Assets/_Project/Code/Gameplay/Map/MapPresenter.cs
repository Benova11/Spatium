using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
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
    /// The map view (UX spec §3): bodies, their orbits and the vehicle's predicted trajectory, rescaled every
    /// frame around the focus so the camera always sits a fixed distance from it. All positions are computed in
    /// double precision relative to the focus before they become scene floats.
    /// </summary>
    public sealed class MapPresenter : IFramePresenter, IViewMode, IViewModeCommands, IMapReadModel
    {
        const int OrbitSamples = 256;

        readonly MapView _view;
        readonly MapSettings _settings;
        readonly MapInputs _inputs;
        readonly IUniverseReader _universe;
        readonly ISolarSystem _system;
        readonly IMapTrajectory _trajectory;
        readonly IBodyPresentationCatalog _presentation;

        readonly List<MapMarker> _markers = new List<MapMarker>();
        readonly Vector3[] _linePoints;
        readonly Dictionary<string, Vector3d[]> _bodyOrbits = new Dictionary<string, Vector3d[]>();
        int _focusIndex; // 0 = the vehicle, 1.. = bodies in catalog order
        double _viewDistance = 2.5e7;
        double _targetViewDistance = 2.5e7;
        float _azimuth = 20f;
        float _elevation = 35f;
        float _sincePrediction = float.MaxValue;
        Vector3d _focusInRoot;
        double _scale;
        bool _viewInitialised;

        public MapPresenter(MapView view, MapSettings settings, MapInputs inputs, IUniverseReader universe,
            ISolarSystem system, IMapTrajectory trajectory, IBodyPresentationCatalog presentation)
        {
            _view = view;
            _settings = settings;
            _inputs = inputs;
            _universe = universe;
            _system = system;
            _trajectory = trajectory;
            _presentation = presentation;
            _linePoints = new Vector3[System.Math.Max(OrbitSamples, settings.SamplesPerPatch)];
        }

        public bool MapOpen { get; private set; }

        public IReadOnlyList<MapMarker> Markers => _markers;

        public string FocusName { get; private set; } = string.Empty;

        public double MetresPerPixel { get; private set; }

        public Vector2 ViewportPixels { get; private set; } = new Vector2(1920f, 1080f);

        public void SetMapOpen(bool open)
        {
            if (MapOpen == open)
            {
                return;
            }

            MapOpen = open;
            _view.SetVisible(open);
            _sincePrediction = float.MaxValue;
        }

        public void SetMapViewDistance(double metres)
        {
            _targetViewDistance = _viewDistance = MathD.Clamp(metres, _settings.MinViewDistance, _settings.MaxViewDistance);
        }

        public void FocusNext() => CycleFocus(+1);

        public void Present(float frameSeconds)
        {
            if (!_viewInitialised)
            {
                // The view is driven only from the frame loop, never from construction (rules §3): it starts hidden
                // unless a command opened the map before the first frame.
                _viewInitialised = true;
                _view.SetVisible(MapOpen);
            }

            SessionInputFrame session = _inputs.Session.Read();
            if (session.MapToggle)
            {
                SetMapOpen(!MapOpen);
            }

            if (!MapOpen)
            {
                return;
            }

            if (session.FocusNext)
            {
                CycleFocus(+1);
            }
            else if (session.FocusPrevious)
            {
                CycleFocus(-1);
            }

            UpdateCamera(frameSeconds);

            _sincePrediction += frameSeconds;
            if (_sincePrediction >= _settings.PredictionIntervalSeconds)
            {
                _sincePrediction = 0f;
                _trajectory.Refresh();
            }

            // The frame's render time (set with the floating origin), so the map lines up with the interpolated state.
            double time = _inputs.Origin.Time;
            _focusInRoot = FocusInRoot(time);
            _scale = _settings.CameraDistanceUnits / _viewDistance;
            // The camera's own pixel size: the screen in play, the target texture in a capture.
            ViewportPixels = new Vector2(_view.Camera.pixelWidth, _view.Camera.pixelHeight);
            MetresPerPixel = _viewDistance * 2.0 * System.Math.Tan(_view.Camera.fieldOfView * 0.5 * MathD.DegreesToRadians) / ViewportPixels.y;

            _markers.Clear();
            DrawBodies(time);
            DrawLines(time);
        }

        void CycleFocus(int direction)
        {
            int count = _system.Bodies.Bodies.Count + 1;
            _focusIndex = ((_focusIndex + direction) % count + count) % count;
        }

        void UpdateCamera(float frameSeconds)
        {
            CameraInputFrame input = _inputs.Camera.Read();
            _azimuth += input.OrbitDelta.x * _settings.DegreesPerPixel;
            _elevation = Mathf.Clamp(_elevation - input.OrbitDelta.y * _settings.DegreesPerPixel, -89f, 89f);
            if (input.ZoomNotches != 0f)
            {
                double factor = input.FastZoom ? _settings.FastZoomPerNotch : _settings.ZoomPerNotch;
                _targetViewDistance = MathD.Clamp(_targetViewDistance * System.Math.Pow(factor, -input.ZoomNotches),
                    _settings.MinViewDistance, _settings.MaxViewDistance);
            }

            double blend = 1.0 - System.Math.Exp(-frameSeconds / System.Math.Max(1e-4, _settings.ZoomDampingSeconds));
            _viewDistance = System.Math.Exp(MathD.Lerp(System.Math.Log(_viewDistance), System.Math.Log(_targetViewDistance), blend));

            Quaternion rotation = Quaternion.Euler(_elevation, _azimuth, 0f);
            _view.SetCameraPose(rotation * Vector3.back * _settings.CameraDistanceUnits, rotation);
        }

        Vector3d FocusInRoot(double time)
        {
            if (_focusIndex == 0 && _universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                FocusName = vehicle.Name;
                return _system.PositionInRoot(vehicle.ReferenceBody, vehicle.Position, time);
            }

            int bodyIndex = System.Math.Max(0, _focusIndex - 1);
            CelestialBodyDefinition body = _system.Bodies.Bodies[bodyIndex];
            FocusName = body.Name;
            return _system.PositionInRoot(body.Id, Vector3d.Zero, time);
        }

        Vector3 ToMap(Vector3d positionInRoot) => SceneSpace.ToScene((positionInRoot - _focusInRoot) * _scale);

        void DrawBodies(double time)
        {
            IReadOnlyList<CelestialBodyDefinition> bodies = _system.Bodies.Bodies;
            bool hasVehicle = _universe.TryGetActiveVehicle(out IVehicleReader vehicle);
            _view.SetBodyCount(bodies.Count + (hasVehicle ? 1 : 0));

            for (int i = 0; i < bodies.Count; i++)
            {
                CelestialBodyDefinition body = bodies[i];
                CelestialBodyAsset look = _presentation.Get(body.Id);
                Vector3 position = ToMap(_system.PositionInRoot(body.Id, Vector3d.Zero, time));
                float diameter = Mathf.Max((float)(2.0 * body.Radius * _scale), _settings.MinBodyDiameterUnits);
                bool resolved = 2.0 * body.Radius * _scale > _settings.MinBodyDiameterUnits;
                Quaternion rotation = SceneSpace.ToScene(_system.Frames.BodyFixedToInertial(body.Id, time));
                _view.SetBody(i, position, rotation, diameter, resolved && look.MapTexture != null ? Color.white : look.MapColour,
                    resolved ? look.MapTexture : null);
                AddMarker(MapMarkerKind.Body, position, body.Name, double.NaN, double.NaN);
            }

            if (hasVehicle)
            {
                Vector3 position = ToMap(_system.PositionInRoot(vehicle.ReferenceBody, vehicle.Position, time));
                _view.SetBody(bodies.Count, position, Quaternion.identity, _settings.VehicleDiameterUnits, _settings.VehicleColour, null);
                AddMarker(MapMarkerKind.Vehicle, position, vehicle.Name, double.NaN, double.NaN);
            }
        }

        void DrawLines(double time)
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

            _view.SetLineCount(orbiting + _trajectory.PatchCount);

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

            for (int i = 0; i < _trajectory.PatchCount; i++)
            {
                IMapPatch patch = _trajectory.Patches[i];
                Vector3d bodyInRoot = _system.PositionInRoot(patch.Body, Vector3d.Zero, time);
                for (int p = 0; p < patch.Count; p++)
                {
                    _linePoints[p] = ToMap(bodyInRoot + patch.Points[p]);
                }

                _view.SetLine(line++, _linePoints, patch.Count, _settings.VehicleOrbitColour, _settings.LineWidthUnits, patch.Closed);

                if (patch.HasApsides)
                {
                    AddMarker(MapMarkerKind.Periapsis, ToMap(bodyInRoot + patch.Periapsis), string.Empty, patch.PeriapsisAltitude,
                        TimeUntil(patch.PeriapsisTime, patch.Period, time));
                    AddMarker(MapMarkerKind.Apoapsis, ToMap(bodyInRoot + patch.Apoapsis), string.Empty, patch.ApoapsisAltitude,
                        TimeUntil(patch.ApoapsisTime, patch.Period, time));
                }

                if (patch.End == Spatium.Core.Prediction.TrajectoryPatchEnd.Impact)
                {
                    AddMarker(MapMarkerKind.Impact, ToMap(bodyInRoot + patch.EndPoint), string.Empty, 0.0, patch.EndTime - time);
                }
                else if (patch.End == Spatium.Core.Prediction.TrajectoryPatchEnd.ReferenceChange)
                {
                    AddMarker(MapMarkerKind.ReferenceChange, ToMap(bodyInRoot + patch.EndPoint), string.Empty, double.NaN, patch.EndTime - time);
                }
            }
        }

        /// <summary>
        /// Seconds from <paramref name="now"/> until a passage at <paramref name="passage"/> that recurs every
        /// <paramref name="period"/>: the trajectory is refreshed only every few frames, and at high warp the vehicle may
        /// have passed the apsis since — the next passage is then a whole number of periods later.
        /// </summary>
        static double TimeUntil(double passage, double period, double now)
        {
            double until = passage - now;
            if (until < 0 && period > 0 && !double.IsInfinity(period))
            {
                until += System.Math.Ceiling(-until / period) * period;
            }

            return until;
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

        void AddMarker(MapMarkerKind kind, Vector3 mapPosition, string label, double altitude, double timeTo)
        {
            Vector3 screen = _view.Camera.WorldToScreenPoint(mapPosition);
            bool onScreen = screen.z > 0f && screen.x >= 0f && screen.x <= ViewportPixels.x && screen.y >= 0f && screen.y <= ViewportPixels.y;
            _markers.Add(new MapMarker(kind, new Vector2(screen.x, screen.y), onScreen, label, altitude, timeTo));
        }
    }
}
