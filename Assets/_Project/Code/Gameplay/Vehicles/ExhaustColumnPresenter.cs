using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// The exhaust column (S6 T10; after <see cref="VehiclesPresenter"/>): while the active vehicle fires in air, the point where its
    /// exhaust has cooled (<see cref="ExhaustColumnSettings.FormDistance"/> down the jet) is recorded every few tens of metres as a
    /// body-fixed point with the time it formed, how wide (the engines' summed level) and how thick (the same exhaust spread over more
    /// metres as the vehicle speeds up) — so the column stays where it was laid down over the turning ground, persists for minutes after
    /// the vehicle has gone, spreads and shears in the wind (in the shader, from the age). The newest point rides with the nozzles each
    /// frame, so the column reaches the vehicle without a gap. Its points are kept in a body-fixed frame at the first one (float offsets
    /// stay centimetre-exact for hundreds of kilometres) and the view is posed through the floating origin. Presentation only.
    /// </summary>
    public sealed class ExhaustColumnPresenter : IFramePresenter
    {
        readonly IVehicleExhaustReader _exhaust;
        readonly IFloatingOrigin _origin;
        readonly IBodyCatalog _bodies;
        readonly IBodyFrames _frames;
        readonly IVehicleEnvironment _environment;
        readonly IExhaustColumnViews _views;
        readonly ExhaustColumnSettings _settings;
        readonly SkySettings _sky;

        // The points, oldest first: body-fixed offsets from the anchor (scene axes), when they formed (s after the anchor), σ₀, the
        // thickness side on where they formed, altitude (m), and whether a point starts a new strip (the engines were off before it).
        readonly Vector3[] _points;
        readonly float[] _formed, _sigma, _thickness, _altitude;
        readonly bool[] _starts;
        int _count;
        bool _headLive;

        // The strip handed to the view (preallocated: no per-frame allocations).
        readonly List<Vector3> _vertices, _tangents;
        readonly List<Vector4> _shape, _height;
        readonly List<int> _indices;

        BodyId _body = BodyId.None;
        Vector3d _anchor;
        double _anchorTime;
        Vector3 _windLow, _windJet, _windHigh;
        Vector3d _lastHead;
        double _lastHeadTime = double.NaN;
        float _speed;
        double _lastPresentTime = double.NegativeInfinity;
        bool _dirty;

        // The column is dropped this many lives after its newest point formed (it has faded to nothing); the speed's smoothing time, s.
        const float ExpiryLives = 4f;
        const float SpeedSmoothing = 0.07f;

        public ExhaustColumnPresenter(IVehicleExhaustReader exhaust, IFloatingOrigin origin, ISolarSystem solarSystem, IVehicleEnvironment environment,
            IExhaustColumnViews views, ExhaustColumnSettings settings, SkySettings sky)
        {
            _exhaust = exhaust;
            _origin = origin;
            _bodies = solarSystem.Bodies;
            _frames = solarSystem.Frames;
            _environment = environment;
            _views = views;
            _settings = settings;
            _sky = sky;
            int capacity = settings.Capacity;
            _points = new Vector3[capacity];
            _formed = new float[capacity];
            _sigma = new float[capacity];
            _thickness = new float[capacity];
            _altitude = new float[capacity];
            _starts = new bool[capacity];
            _vertices = new List<Vector3>(capacity * 2);
            _tangents = new List<Vector3>(capacity * 2);
            _shape = new List<Vector4>(capacity * 2);
            _height = new List<Vector4>(capacity * 2);
            _indices = new List<int>(capacity * 6);
        }

        public void Present(float frameSeconds)
        {
            ExhaustColumnView view = _views.Column;
            double time = _origin.Time;
            // The clock went back (a revert or a checkpoint restored): the column laid down after that moment never happened.
            // Long after the newest point formed, it has faded away: nothing left to draw.
            if (_count > 0 && (time < _lastPresentTime || time - _anchorTime - _formed[_count - 1] > ExpiryLives * _settings.Life))
            {
                _count = 0;
                _headLive = false;
            }

            _lastPresentTime = time;
            QuaternionD inertialFromBody = _frames.BodyFixedToInertial(_origin.Body, time);
            Record(time, inertialFromBody, frameSeconds);
            if (_count < 2 || _origin.Body != _body)
            {
                view.SetVisible(false);
                return;
            }

            view.SetVisible(true);
            view.SetPose(_origin.ToScene(_body, inertialFromBody.Rotate(_anchor)), SceneSpace.ToScene(inertialFromBody));
            if (_dirty)
            {
                // Uploaded only when a point moved or was added (the shader ages and spreads the column by itself).
                BuildStrip(view);
                _dirty = false;
            }

            Vector3 spread = _settings.Spread;
            float sun = (float)_sky.SunIlluminance;
            view.SetLook((float)(time - _anchorTime), Knot(_windLow, _settings.WindLow.z), Knot(_windJet, _settings.WindJet.z), Knot(_windHigh, _settings.WindHigh.z),
                spread, new Vector4(1f, _settings.Life, _settings.ThinAbove.x, _settings.ThinAbove.y), new Vector4(sun, sun, sun, _settings.Albedo));
        }

        static Vector4 Knot(Vector3 wind, float altitude) => new Vector4(wind.x, wind.y, wind.z, altitude);

        void Record(double time, QuaternionD inertialFromBody, float frameSeconds)
        {
            BodyId body = _origin.Body;
            if (!_exhaust.TryGetActiveExhaust(out VehicleExhaust exhaust) || exhaust.Firing == 0)
            {
                _headLive = false;
                _lastHeadTime = double.NaN;
                return;
            }

            // Where the exhaust has cooled: down the jet from the nozzles (scene → the origin body's inertial axes → body-fixed).
            Vector3 headScene = exhaust.NozzleCentre + exhaust.Direction * _settings.FormDistance;
            Vector3d inertial = _origin.Position + SceneSpace.ToCore(headScene);
            Vector3d bodyFixed = inertialFromBody.Inverse.Rotate(inertial);
            double radius = bodyFixed.Magnitude;
            float altitude = (float)(radius - _bodies.Get(body).Radius);
            float air = _environment.AirFraction(body, radius);

            // The vehicle's speed over the ground, from the head's own motion (smoothed).
            if (!double.IsNaN(_lastHeadTime) && time > _lastHeadTime)
            {
                float speed = (float)((bodyFixed - _lastHead).Magnitude / (time - _lastHeadTime));
                _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-Mathf.Max(frameSeconds, 0f) / SpeedSmoothing));
            }

            _lastHead = bodyFixed;
            _lastHeadTime = time;
            if (air < _settings.MinimumPressure || altitude < _settings.StartHeight)
            {
                _headLive = false;
                return;
            }

            if (_body != body || _count == 0)
            {
                Anchor(body, bodyFixed, time, inertialFromBody);
            }

            float sigma = _settings.InitialSigma * Mathf.Pow(Mathf.Max(exhaust.LevelSum, 0.05f), _settings.SigmaLevelPower);
            float thin = Mathf.Clamp(_settings.ReferenceSpeed / Mathf.Max(_speed, 1f), 0.04f, 1f);
            float thickness = _settings.Opacity * Mathf.Pow(Mathf.Max(exhaust.LevelSum, 0.05f), 1f - _settings.SigmaLevelPower) * thin;
            Vector3 offset = SceneSpace.ToScene(bodyFixed - _anchor);
            float formed = (float)(time - _anchorTime);

            if (!_headLive)
            {
                // A new strip (first firing, or the engines lit again): its first point stays where it formed, then a live head.
                Append(offset, formed, sigma, thickness, altitude, true);
                Append(offset, formed, sigma, thickness, altitude, false);
                _headLive = true;
                return;
            }

            // The live head rides with the nozzles; once it is a spacing past the last fixed point it stays, and a new head goes on.
            int head = _count - 1;
            Set(head, offset, formed, sigma, thickness, altitude);
            float spacing = Mathf.Clamp(altitude * _settings.SpacingPerAltitude, _settings.MinimumSpacing, _settings.MaximumSpacing);
            if ((offset - _points[head - 1]).sqrMagnitude > spacing * spacing)
            {
                Append(offset, formed, sigma, thickness, altitude, false);
            }
        }

        void Anchor(BodyId body, Vector3d bodyFixed, double time, QuaternionD inertialFromBody)
        {
            _body = body;
            _anchor = bodyFixed;
            _anchorTime = time;
            _count = 0;
            _headLive = false;
            // The wind's knots in the column's frame: east and north at the anchor, body-fixed.
            GeodeticCoordinate here = _frames.ToGeodetic(body, inertialFromBody.Rotate(bodyFixed), time);
            QuaternionD local = _frames.LocalFrameToInertial(body, new GeodeticCoordinate(here.Latitude, here.Longitude, 0.0), time);
            Vector3d east = inertialFromBody.Inverse.Rotate(local.Rotate(Vector3d.UnitX));
            Vector3d north = inertialFromBody.Inverse.Rotate(local.Rotate(Vector3d.UnitY));
            _windLow = SceneSpace.ToScene(east * _settings.WindLow.x + north * _settings.WindLow.y);
            _windJet = SceneSpace.ToScene(east * _settings.WindJet.x + north * _settings.WindJet.y);
            _windHigh = SceneSpace.ToScene(east * _settings.WindHigh.x + north * _settings.WindHigh.y);
        }

        void Append(Vector3 offset, float formed, float sigma, float thickness, float altitude, bool starts)
        {
            if (_count == _points.Length)
            {
                // Full: the oldest point goes (a whole ascent fits; this only trims a very long session).
                System.Array.Copy(_points, 1, _points, 0, _count - 1);
                System.Array.Copy(_formed, 1, _formed, 0, _count - 1);
                System.Array.Copy(_sigma, 1, _sigma, 0, _count - 1);
                System.Array.Copy(_thickness, 1, _thickness, 0, _count - 1);
                System.Array.Copy(_altitude, 1, _altitude, 0, _count - 1);
                System.Array.Copy(_starts, 1, _starts, 0, _count - 1);
                _starts[0] = true;
                _count--;
            }

            _starts[_count] = starts;
            Set(_count, offset, formed, sigma, thickness, altitude);
            _count++;
            _dirty = true;
        }

        void Set(int i, Vector3 offset, float formed, float sigma, float thickness, float altitude)
        {
            _dirty = true;
            _points[i] = offset;
            _formed[i] = formed;
            _sigma[i] = sigma;
            _thickness[i] = thickness;
            _altitude[i] = altitude;
        }

        /// <summary>Two vertices per point (either side of the axis; the shader turns the strip to the camera), two triangles per segment.</summary>
        void BuildStrip(ExhaustColumnView view)
        {
            _vertices.Clear();
            _tangents.Clear();
            _shape.Clear();
            _height.Clear();
            _indices.Clear();
            Vector3 min = _points[0], max = _points[0];
            for (int i = 0; i < _count; i++)
            {
                bool hasPrevious = i > 0 && !_starts[i];
                bool hasNext = i + 1 < _count && !_starts[i + 1];
                Vector3 a = hasPrevious ? _points[i - 1] : _points[i];
                Vector3 b = hasNext ? _points[i + 1] : _points[i];
                Vector3 tangent = b - a;
                tangent = tangent.sqrMagnitude > 1e-6f ? tangent.normalized : Vector3.up;
                for (int side = -1; side <= 1; side += 2)
                {
                    _vertices.Add(_points[i]);
                    _tangents.Add(tangent);
                    _shape.Add(new Vector4(side, _formed[i], _sigma[i], _thickness[i]));
                    _height.Add(new Vector4(_altitude[i], 0f, 0f, 0f));
                }

                if (hasPrevious)
                {
                    int v = 2 * i;
                    _indices.Add(v - 2);
                    _indices.Add(v - 1);
                    _indices.Add(v);
                    _indices.Add(v);
                    _indices.Add(v - 1);
                    _indices.Add(v + 1);
                }

                min = Vector3.Min(min, _points[i]);
                max = Vector3.Max(max, _points[i]);
            }

            // Room for the spread and the wind's drift over the column's life.
            var bounds = new Bounds((min + max) * 0.5f, max - min);
            bounds.Expand(2f * _settings.Life * Mathf.Max(_windJet.magnitude, _windHigh.magnitude, _windLow.magnitude) * 0.5f + 20000f);
            view.SetStrip(_vertices, _tangents, _shape, _height, _indices, _vertices.Count, _indices.Count, bounds);
        }
    }
}
