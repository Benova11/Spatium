using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Prediction;
using Spatium.Core.VehicleSystems;
using Spatium.Gameplay.Session;
using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The shadow and LOS rails over the drawn paths (UX living-vehicle §3): a shadow rail 3 px solid <c>line.strong</c> 5 px inside the path (toward
    /// its body), a LOS rail 1.5 px dotted <c>text.secondary</c> 5 px outside, on the plan and on the unburnt current path; and on the plan the
    /// shadow entry / exit and LOS / AOS markers, the next of each family labelled. Appended after the plan layer's lines from the view's pool;
    /// no allocation per frame.
    /// </summary>
    public sealed class MapSystemsRails : IFramePresenter
    {
        const float DuplicatePixels = 16f;

        readonly MapView _view;
        readonly MapSettings _settings;
        readonly IMapProjection _projection;
        readonly IMapMarkerSink _markers;
        readonly MapPlanSources _sources;
        readonly IMapDrawnPaths _drawn;
        readonly IMapSystemsSpans _spans;
        readonly Vector3[] _run;
        readonly List<Vector2> _placed = new List<Vector2>(16);
        int _line;

        public MapSystemsRails(MapView view, MapSettings settings, IMapProjection projection, IMapMarkerSink markers, MapPlanSources sources, IMapDrawnPaths drawn,
            IMapSystemsSpans spans)
        {
            _view = view;
            _settings = settings;
            _projection = projection;
            _markers = markers;
            _sources = sources;
            _drawn = drawn;
            _spans = spans;
            _run = new Vector3[settings.SamplesPerPatch];
        }

        public void Present(float frameSeconds)
        {
            if (!_projection.MapOpen || !_sources.Planning.HasTrajectory)
            {
                return;
            }

            _line = _view.PatternLineCount;
            Rails(_drawn.Plan, _spans.Plan);
            Rails(_drawn.Unburnt, _spans.Unburnt);
            _view.SetPatternLineCount(_line);
            Marks();
        }

        void Rails(MapPathSamples samples, IReadOnlyList<SystemsSpan> spans)
        {
            if (spans.Count == 0)
            {
                return;
            }

            float pixel = _projection.UnitsPerPixel;
            float offset = _settings.RailOffsetPixels * pixel;
            for (int i = 0; i < samples.PatchCount; i++)
            {
                Rail(samples, i, spans, SystemsSpanKind.Shadow, offset, _settings.ShadowRailColour, _settings.ShadowRailPixels * pixel, MapLinePattern.Solid);
                Rail(samples, i, spans, SystemsSpanKind.SignalLoss, -offset, _settings.LossRailColour, _settings.LossRailPixels * pixel, MapLinePattern.Dotted);
            }
        }

        /// <summary>One patch's rail of <paramref name="kind"/>: each run of samples inside a span, moved <paramref name="inward"/> map units toward the body.</summary>
        void Rail(MapPathSamples samples, int index, IReadOnlyList<SystemsSpan> spans, SystemsSpanKind kind, float inward, Color colour, float width,
            MapLinePattern pattern)
        {
            TrajectoryPatch patch = samples.Patch(index);
            double[] times = samples.Times(index);
            Vector3[] points = samples.MapPoints(index);
            bool sameFrame = patch.Body == _projection.FrameBody;
            Vector3 centre = _projection.ToMap(_projection.FrameBodyInRoot);
            int count = 0;
            for (int k = 0; k < samples.Samples; k++)
            {
                if (Inside(spans, kind, _spans.NextVisit(in patch, times[k])))
                {
                    Vector3 body = sameFrame ? centre : BodyAt(patch.Body, times[k]);
                    Vector3 toward = body - points[k];
                    float length = toward.magnitude;
                    _run[count++] = length > 0f ? points[k] + toward * (inward / length) : points[k];
                    continue;
                }

                Flush(ref count, colour, width, pattern);
            }

            Flush(ref count, colour, width, pattern);
        }

        void Flush(ref int count, Color colour, float width, MapLinePattern pattern)
        {
            if (count >= 2)
            {
                _view.SetPatternLineCount(_line + 1);
                float period = pattern == MapLinePattern.Dotted ? (_settings.RailDots.x + _settings.RailDots.y) * _projection.UnitsPerPixel : 0f;
                _view.SetPatternLine(_line++, _run, count, colour, width, false, pattern, period);
            }

            count = 0;
        }

        static bool Inside(IReadOnlyList<SystemsSpan> spans, SystemsSpanKind kind, double time)
        {
            for (int i = 0; i < spans.Count; i++)
            {
                if (spans[i].Kind == kind && time >= spans[i].Start && time <= spans[i].End)
                {
                    return true;
                }
            }

            return false;
        }

        Vector3 BodyAt(BodyId body, double time) =>
            _projection.ToMap(_projection.FrameBodyInRoot + _sources.System.Ephemeris.StateRelativeTo(body, _projection.FrameBody, time).Position);

        /// <summary>The plan's entry / exit and LOS / AOS markers; the next of each family carries its label (UX §3).</summary>
        void Marks()
        {
            IReadOnlyList<SystemsSpan> spans = _spans.Plan;
            double now = _sources.Planning.Now;
            double nextShadow = Next(spans, SystemsSpanKind.Shadow, now), nextLoss = Next(spans, SystemsSpanKind.SignalLoss, now);
            _placed.Clear();
            for (int i = 0; i < spans.Count; i++)
            {
                SystemsSpan span = spans[i];
                bool shadow = span.Kind == SystemsSpanKind.Shadow;
                double next = shadow ? nextShadow : nextLoss;
                if (!span.CutStart && span.Start >= now)
                {
                    Mark(shadow ? MapMarkerKind.ShadowEntry : MapMarkerKind.SignalLoss, span.Start, span.Body, span.Start == next, now);
                }

                if (!span.CutEnd && span.End >= now)
                {
                    Mark(shadow ? MapMarkerKind.ShadowExit : MapMarkerKind.SignalAcquisition, span.End, span.Body, span.End == next, now);
                }
            }
        }

        /// <summary>The first entry or exit of <paramref name="kind"/> after <paramref name="now"/> (NaN: none).</summary>
        static double Next(IReadOnlyList<SystemsSpan> spans, SystemsSpanKind kind, double now)
        {
            double best = double.NaN;
            for (int i = 0; i < spans.Count; i++)
            {
                if (spans[i].Kind != kind)
                {
                    continue;
                }

                if (!spans[i].CutStart && spans[i].Start >= now && !(spans[i].Start >= best))
                {
                    best = spans[i].Start;
                }

                if (!spans[i].CutEnd && spans[i].End >= now && !(spans[i].End >= best))
                {
                    best = spans[i].End;
                }
            }

            return best;
        }

        void Mark(MapMarkerKind kind, double time, BodyId body, bool labelled, double now)
        {
            if (!_sources.Sampler.TrySampleAt(_sources.Planning.Plan, time, _projection.FrameBody, out TrajectoryPoint point))
            {
                return;
            }

            Vector3 map = _projection.ToMap(_projection.FrameBodyInRoot + point.StateInFrame.Position);
            bool front = _projection.ToScreen(map, out Vector2 screen);
            // A closed orbit's window holds a revolution and a half: a second pass over the same point is not drawn twice.
            for (int i = 0; i < _placed.Count; i++)
            {
                if ((_placed[i] - screen).sqrMagnitude < DuplicatePixels * DuplicatePixels)
                {
                    return;
                }
            }

            _placed.Add(screen);
            string name = body.IsNone ? string.Empty : _sources.System.Bodies.Get(body).Name;
            _markers.Add(new MapMarker(kind, screen, front && _projection.OnScreen(screen), string.Empty, double.NaN, time - now, name, false, 0, double.NaN,
                labelled));
        }
    }
}
