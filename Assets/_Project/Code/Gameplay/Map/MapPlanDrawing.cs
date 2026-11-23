using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The map's plan layer, drawing (planning UX §3.3, §8): the plan's patches and — once a node exists — the unburnt current
    /// path, in the draw frame (the map's focused body, sampled at each point's own instant), styled per patch by dash,
    /// brightness and label; the target ghost at SOI entry or closest approach with its SOI and the CA tie; the path's event
    /// markers (Ap/Pe per patch with their body, SOI points, impact, nodes, relative AN/DN) and the reference grid (<c>F3</c>).
    /// Lines come from the view's pool; samples are re-taken only when the prediction or the frame changes.
    /// </summary>
    public sealed class MapPlanDrawing : IFramePresenter, IMapPathPicking, IMapDrawnPaths
    {
        const int CirclePoints = 96;
        const int MaxGridRings = 6;
        const float MinGhostPixels = 6f;

        readonly MapView _view;
        readonly MapSettings _settings;
        readonly IMapProjection _projection;
        readonly IMapMarkerSink _markers;
        readonly MapPlanSources _sources;
        readonly IMapPlanLayerState _layer;
        readonly MapPathSamples _plan;
        readonly MapPathSamples _path;
        readonly MapPathSamples _moveBase;
        readonly Vector3[] _scratch = new Vector3[CirclePoints];
        int _line;
        int _gridMode;

        public MapPlanDrawing(MapView view, MapSettings settings, IMapProjection projection, IMapMarkerSink markers, MapPlanSources sources,
            IMapPlanLayerState layer)
        {
            _view = view;
            _settings = settings;
            _projection = projection;
            _markers = markers;
            _sources = sources;
            _layer = layer;
            const int patches = 8;
            _plan = new MapPathSamples(patches, settings.SamplesPerPatch);
            _path = new MapPathSamples(patches, settings.SamplesPerPatch);
            _moveBase = new MapPathSamples(patches, settings.SamplesPerPatch);
        }

        IPlanningReadModel Planning => _sources.Planning;

        public MapPathSamples Plan => _plan;

        public MapPathSamples Unburnt => _path;

        public bool TryPickPlan(Vector2 cursor, float maxPixels, out double time, out Vector2 at) =>
            _plan.TryPick(cursor, maxPixels, 0, _plan.PatchCount, out time, out at, out _);

        public bool TryPickMoveBase(Vector2 cursor, float maxPixels, out double time, out Vector2 at) =>
            _moveBase.TryPick(cursor, maxPixels, 0, _moveBase.PatchCount, out time, out at, out _);

        public void Present(float frameSeconds)
        {
            if (!_projection.MapOpen)
            {
                return;
            }

            if (_sources.Keys.Read().Grid)
            {
                _gridMode = (_gridMode + 1) % 3;
            }

            _line = 0;
            if (Planning.HasTrajectory)
            {
                DrawPaths();
                DrawEncounter();
                AddEventMarkers();
                AddRelativeNodes();
            }
            else
            {
                _plan.Clear();
                _path.Clear();
                _moveBase.Clear();
                _layer.SetDrawnExtent(0.0);
            }

            DrawGrid();
            _view.SetPatternLineCount(_line);
        }

        void DrawPaths()
        {
            BodyId frame = _projection.FrameBody;
            ITrajectorySampler sampler = _sources.Sampler;
            int version = Planning.PredictionVersion;
            bool hasNodes = Planning.Nodes.Count > 0;
            _plan.Resample(Planning.Plan, version, frame, sampler);
            _plan.Project(_projection);
            if (hasNodes)
            {
                _path.Resample(Planning.Path, version, frame, sampler);
                _path.Project(_projection);
            }
            else
            {
                _path.Clear();
            }

            if (Planning.HasMoveBase)
            {
                _moveBase.Resample(Planning.MoveBase, version, frame, sampler);
                _moveBase.Project(_projection);
            }
            else
            {
                _moveBase.Clear();
            }

            _layer.SetDrawnExtent(System.Math.Max(_plan.Extent, _path.Extent));

            float width = _settings.LineWidthUnits;
            if (hasNodes)
            {
                // What happens if you do not burn: the current path, thin and dim, under the plan.
                Color unburnt = Dim(_settings.VehicleOrbitColour, _settings.UnburntBrightness);
                for (int i = 0; i < _path.PatchCount; i++)
                {
                    Line(_path.MapPoints(i), _path.Samples, unburnt, width * _settings.ThinWidthFraction, i == 0 ? MapLinePattern.Solid : MapLinePattern.LongDash);
                }
            }

            int groupStart = 0;
            for (int i = 0; i < _plan.PatchCount; i++)
            {
                TrajectoryPatch patch = _plan.Patch(i);
                if (i > 0 && _plan.Patch(i - 1).AfterNode != patch.AfterNode)
                {
                    groupStart = i;
                }

                int order = i - groupStart;
                float brightness = _settings.LaterPatchBrightness(order);
                if (patch.IsPlanned)
                {
                    Line(_plan.MapPoints(i), _plan.Samples, Dim(_settings.PlannedColour, brightness), width, MapLinePattern.ShortDash);
                }
                else
                {
                    Line(_plan.MapPoints(i), _plan.Samples, Dim(_settings.VehicleOrbitColour, brightness), width,
                        order == 0 ? MapLinePattern.Solid : MapLinePattern.LongDash);
                }
            }
        }

        /// <summary>The target ghost at SOI entry (or closest approach), its SOI, and the CA tie (UX §3.3).</summary>
        void DrawEncounter()
        {
            PlanTarget target = Planning.Target;
            // In the target's own frame its ghost is the body itself: nothing to draw.
            if (target.Kind != TargetKind.Body || target.Body == _projection.FrameBody || Planning.ReferenceBody == target.Body)
            {
                return;
            }

            bool plan = Planning.Nodes.Count > 0;
            EncounterReadout encounter = plan ? Planning.PlanEncounter : Planning.PathEncounter;
            bool soi = !double.IsNaN(encounter.SoiEntryTime) && encounter.Body == target.Body;
            bool ca = !soi && encounter.Kind == EncounterKind.ClosestApproach && !double.IsNaN(encounter.ClosestTime);
            if (!soi && !ca)
            {
                return;
            }

            double time = soi ? encounter.SoiEntryTime : encounter.ClosestTime;
            CelestialBodyDefinition body = _sources.System.Bodies.Get(target.Body);
            Vector3 centre = MapOf(target.Body, Vector3d.Zero, time);
            float pixel = _projection.UnitsPerPixel;
            float radius = Mathf.Max((float)(body.Radius * _projection.Scale), MinGhostPixels * 0.5f * pixel);
            Circle(centre, radius, _settings.GhostColour, _settings.LineWidthUnits * _settings.ThinWidthFraction, MapLinePattern.ShortDash);
            Circle(centre, (float)(body.SphereOfInfluenceRadius * _projection.Scale), _settings.GhostColour,
                _settings.LineWidthUnits * _settings.ThinWidthFraction, MapLinePattern.Dotted);
            AddMarker(MapMarkerKind.TargetGhost, centre, body.Name, double.NaN, time - Planning.Now, body.Name, plan, 0, soi ? 0.0 : 1.0, false);

            if (ca && _sources.Sampler.TrySampleAt(plan ? Planning.Plan : Planning.Path, encounter.ClosestTime, _projection.FrameBody, out TrajectoryPoint point))
            {
                Vector3 vehicle = _projection.ToMap(_projection.FrameBodyInRoot + point.StateInFrame.Position);
                _scratch[0] = vehicle;
                _scratch[1] = centre;
                Line(_scratch, 2, _settings.PlannedColour, _settings.LineWidthUnits * _settings.ThinWidthFraction, MapLinePattern.Dotted);
                AddMarker(MapMarkerKind.ClosestApproach, vehicle, string.Empty, double.NaN, encounter.ClosestTime - Planning.Now, body.Name, plan, 0,
                    encounter.ClosestDistance, true);
            }
        }

        /// <summary>The plan's events: apsides per patch with their body, SOI points, impact and nodes.</summary>
        void AddEventMarkers()
        {
            TrajectoryPrediction prediction = Planning.Plan;
            IReadOnlyList<TrajectoryEvent> events = prediction.Events;
            double now = Planning.Now;
            PlanTarget target = Planning.Target;
            float minimumSpan = _sources.Settings.ApsisLabelMinOrbitPixels;
            for (int i = 0; i < events.Count; i++)
            {
                TrajectoryEvent e = events[i];
                if (e.Time < now || e.PatchIndex >= prediction.Patches.Count)
                {
                    continue;
                }

                bool planned = prediction.Patches[e.PatchIndex].IsPlanned;
                switch (e.Kind)
                {
                    case TrajectoryEventKind.Periapsis:
                    case TrajectoryEventKind.Apoapsis:
                    {
                        CelestialBodyDefinition body = _sources.System.Bodies.Get(e.Body);
                        bool small = e.PatchIndex < _plan.PatchCount && _plan.ScreenSpan(e.PatchIndex) < minimumSpan;
                        AddMarker(e.Kind == TrajectoryEventKind.Periapsis ? MapMarkerKind.Periapsis : MapMarkerKind.Apoapsis,
                            MapOf(e.Body, e.State.Position, e.Time), string.Empty, e.Distance - body.Radius, e.Time - now, body.Name, planned, 0,
                            small ? 1.0 : 0.0, target.Kind == TargetKind.Body && e.Body == target.Body && e.Kind == TrajectoryEventKind.Periapsis);
                        break;
                    }

                    case TrajectoryEventKind.ReferenceChange:
                    {
                        bool exit = !e.OtherBody.IsNone && _sources.System.Bodies.Get(e.OtherBody).Parent == e.Body;
                        string name = _sources.System.Bodies.Get(exit ? e.OtherBody : e.Body).Name;
                        AddMarker(MapMarkerKind.ReferenceChange, MapOf(e.Body, e.State.Position, e.Time), string.Empty, double.NaN, e.Time - now, name,
                            planned, 0, exit ? 1.0 : 0.0, target.Kind == TargetKind.Body && e.Body == target.Body);
                        break;
                    }

                    case TrajectoryEventKind.Impact:
                        AddMarker(MapMarkerKind.Impact, MapOf(e.Body, e.State.Position, e.Time), string.Empty, 0.0, e.Time - now,
                            _sources.System.Bodies.Get(e.Body).Name, planned, 0, double.NaN, false);
                        break;

                    case TrajectoryEventKind.Node:
                        if (e.NodeIndex >= 0 && e.NodeIndex < Planning.Nodes.Count)
                        {
                            PlanningNodeReadout node = Planning.Nodes[e.NodeIndex];
                            bool selected = e.NodeIndex == Planning.SelectedIndex;
                            bool next = ManoeuvreNodeStates.IsUpcoming(node.State);
                            AddMarker(MapMarkerKind.Node, MapOf(e.Body, e.State.Position, e.Time), string.Empty, double.NaN, e.Time - now,
                                string.Empty, true, node.Id, e.NodeIndex + 1, selected || next, (int)node.State);
                        }

                        break;
                }
            }
        }

        /// <summary>Relative AN/DN to the target's plane on the current orbit (UX §2.2), when the target orbits the reference body.</summary>
        void AddRelativeNodes()
        {
            if (!Planning.HasTargetReadout || Planning.TargetReadout.IsReferenceBody || !Planning.TargetReadout.HasPhaseAngle)
            {
                return;
            }

            TargetReadout readout = Planning.TargetReadout;
            AddRelativeNode(MapMarkerKind.AscendingNode, readout.TimeToAscendingNode, readout.RelativeInclination);
            AddRelativeNode(MapMarkerKind.DescendingNode, readout.TimeToDescendingNode, readout.RelativeInclination);
        }

        void AddRelativeNode(MapMarkerKind kind, double timeTo, double inclination)
        {
            if (double.IsNaN(timeTo) || double.IsInfinity(timeTo) ||
                !_sources.Sampler.TrySampleAt(Planning.Path, Planning.Now + timeTo, _projection.FrameBody, out TrajectoryPoint point))
            {
                return;
            }

            AddMarker(kind, _projection.ToMap(_projection.FrameBodyInRoot + point.StateInFrame.Position), string.Empty, double.NaN, timeTo,
                Planning.TargetName, false, 0, inclination, false);
        }

        /// <summary>The reference grid (UX §8, <c>F3</c>): off → ecliptic → the focused body's equator; rings at 1-2-5 distances, 30° spokes.</summary>
        void DrawGrid()
        {
            if (_gridMode == 0)
            {
                return;
            }

            CelestialBodyDefinition body = _sources.System.Bodies.Get(_projection.FrameBody);
            Vector3d normal = _gridMode == 1 ? Vector3d.UnitZ : body.RotationAxis.Normalized;
            Vector3d u = Vector3d.Cross(normal, System.Math.Abs(normal.X) < 0.9 ? Vector3d.UnitX : Vector3d.UnitY).Normalized;
            Vector3d v = Vector3d.Cross(normal, u);
            Vector3d centre = _projection.FrameBodyInRoot;
            float width = _settings.LineWidthUnits * _settings.ThinWidthFraction;

            double radius = NiceStep(_projection.ViewDistance * 0.12);
            double outer = 0.0;
            for (int ring = 0; ring < MaxGridRings && radius <= _projection.ViewDistance * 1.2; ring++)
            {
                for (int k = 0; k < CirclePoints; k++)
                {
                    double angle = MathD.TwoPi * k / (CirclePoints - 1);
                    _scratch[k] = _projection.ToMap(centre + (u * System.Math.Cos(angle) + v * System.Math.Sin(angle)) * radius);
                }

                Line(_scratch, CirclePoints, _settings.GridColour, width, MapLinePattern.Solid);
                AddMarker(MapMarkerKind.GridRing, _projection.ToMap(centre + u * radius), string.Empty, double.NaN, double.NaN, string.Empty, false, 0,
                    radius, false);
                outer = radius;
                radius = NextNice(radius);
            }

            for (int spoke = 0; spoke < 6 && outer > 0; spoke++)
            {
                double angle = spoke * System.Math.PI / 6.0;
                Vector3d direction = u * System.Math.Cos(angle) + v * System.Math.Sin(angle);
                _scratch[0] = _projection.ToMap(centre - direction * outer);
                _scratch[1] = _projection.ToMap(centre + direction * outer);
                Line(_scratch, 2, _settings.GridColour, width, MapLinePattern.Solid);
            }
        }

        /// <summary>The largest 1, 2 or 5 × 10ⁿ not above <paramref name="metres"/>.</summary>
        static double NiceStep(double metres)
        {
            double decade = System.Math.Pow(10, System.Math.Floor(System.Math.Log10(System.Math.Max(metres, 1.0))));
            double mantissa = metres / decade;
            return (mantissa >= 5 ? 5 : mantissa >= 2 ? 2 : 1) * decade;
        }

        /// <summary>The next 1-2-5 step up.</summary>
        static double NextNice(double value)
        {
            double decade = System.Math.Pow(10, System.Math.Floor(System.Math.Log10(value) + 1e-9));
            double mantissa = System.Math.Round(value / decade);
            return mantissa < 2 ? 2 * decade : mantissa < 5 ? 5 * decade : 10 * decade;
        }

        Vector3 MapOf(BodyId body, Vector3d position, double time)
        {
            BodyId frame = _projection.FrameBody;
            Vector3d inFrame = body == frame ? position : position + _sources.System.Ephemeris.StateRelativeTo(body, frame, time).Position;
            return _projection.ToMap(_projection.FrameBodyInRoot + inFrame);
        }

        void Circle(Vector3 centre, float radius, Color colour, float width, MapLinePattern pattern)
        {
            Vector3 right = _projection.CameraRight, up = _projection.CameraUp;
            for (int k = 0; k < CirclePoints; k++)
            {
                float angle = Mathf.PI * 2f * k / (CirclePoints - 1);
                _scratch[k] = centre + (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius;
            }

            Line(_scratch, CirclePoints, colour, width, pattern);
        }

        void Line(Vector3[] points, int count, Color colour, float width, MapLinePattern pattern)
        {
            _view.SetPatternLineCount(_line + 1);
            _view.SetPatternLine(_line++, points, count, colour, width, false, pattern, Period(pattern));
        }

        /// <summary>A pattern's repeat in map units (its on + off pixels at the focus).</summary>
        float Period(MapLinePattern pattern)
        {
            Vector2 dash = pattern switch
            {
                MapLinePattern.LongDash => _settings.LongDash,
                MapLinePattern.ShortDash => _settings.ShortDash,
                MapLinePattern.Dotted => _settings.Dots,
                _ => Vector2.zero,
            };

            return (dash.x + dash.y) * _projection.UnitsPerPixel;
        }

        static Color Dim(Color colour, float brightness) => new Color(colour.r * brightness, colour.g * brightness, colour.b * brightness, colour.a);

        void AddMarker(MapMarkerKind kind, Vector3 map, string label, double altitude, double timeTo, string bodyName, bool planned, int id,
            double value, bool emphasised, int state = 0)
        {
            bool front = _projection.ToScreen(map, out Vector2 screen);
            _markers.Add(new MapMarker(kind, screen, front && _projection.OnScreen(screen), label, altitude, timeTo, bodyName, planned, id, value,
                emphasised, state));
        }
    }
}
