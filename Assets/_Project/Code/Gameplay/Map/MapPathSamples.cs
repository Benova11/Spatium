using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Prediction;
using Spatium.Gameplay.Planning;
using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// One prediction's patches sampled for the map, in the draw frame's body frame (Core's <see cref="ITrajectorySampler.SampleInFrame"/>:
    /// each point at its own instant) with each point's time, then projected each frame to map units and screen pixels. Buffers
    /// are allocated once (patch limit × samples); re-sampled only when the prediction or the draw frame changes.
    /// </summary>
    public sealed class MapPathSamples
    {
        readonly int _samples;
        readonly Vector3d[][] _frame;
        readonly double[][] _times;
        readonly Vector3[][] _map;
        readonly Vector2[][] _screen;
        readonly bool[][] _visible;
        readonly TrajectoryPatch[] _patches;
        int _version = -1;
        BodyId _frameBody;
        TrajectoryPrediction _source;

        public MapPathSamples(int maxPatches, int samples)
        {
            _samples = samples;
            _frame = new Vector3d[maxPatches][];
            _times = new double[maxPatches][];
            _map = new Vector3[maxPatches][];
            _screen = new Vector2[maxPatches][];
            _visible = new bool[maxPatches][];
            _patches = new TrajectoryPatch[maxPatches];
            for (int i = 0; i < maxPatches; i++)
            {
                _frame[i] = new Vector3d[samples];
                _times[i] = new double[samples];
                _map[i] = new Vector3[samples];
                _screen[i] = new Vector2[samples];
                _visible[i] = new bool[samples];
            }
        }

        /// <summary>Sampled patches (the prediction's first ones, up to the buffer's patch limit).</summary>
        public int PatchCount { get; private set; }

        /// <summary>Points per patch.</summary>
        public int Samples => _samples;

        /// <summary>The farthest sampled point from the draw frame's body centre, m.</summary>
        public double Extent { get; private set; }

        public TrajectoryPatch Patch(int index) => _patches[index];

        public Vector3[] MapPoints(int patch) => _map[patch];

        /// <summary>Each sampled point's instant, s since J2000 (as sampled: a closed patch's one revolution from its start).</summary>
        public double[] Times(int patch) => _times[patch];

        /// <summary>Whether each point lies in front of the camera this frame.</summary>
        public bool[] Visible(int patch) => _visible[patch];

        /// <summary>Changes whenever the samples are re-taken or cleared (a layer drawn over them caches by it).</summary>
        public int Revision { get; private set; }

        /// <summary>The prediction these samples were taken from (null when cleared).</summary>
        public TrajectoryPrediction Source => _source;

        /// <summary>Samples <paramref name="prediction"/> in <paramref name="frameBody"/>'s frame unless it already holds that version and frame.</summary>
        public void Resample(TrajectoryPrediction prediction, int version, BodyId frameBody, ITrajectorySampler sampler)
        {
            if (version == _version && frameBody == _frameBody && ReferenceEquals(prediction, _source))
            {
                return;
            }

            Revision++;
            _version = version;
            _frameBody = frameBody;
            _source = prediction;
            PatchCount = System.Math.Min(prediction.Patches.Count, _patches.Length);
            Extent = 0.0;
            for (int i = 0; i < PatchCount; i++)
            {
                TrajectoryPatch patch = prediction.Patches[i];
                _patches[i] = patch;
                sampler.SampleInFrame(patch, frameBody, _frame[i], _samples);
                sampler.SampleTimes(patch, _times[i], _samples);
                for (int k = 0; k < _samples; k++)
                {
                    double r = _frame[i][k].Magnitude;
                    if (r > Extent)
                    {
                        Extent = r;
                    }
                }
            }
        }

        /// <summary>Forgets the samples (nothing drawn).</summary>
        public void Clear()
        {
            if (PatchCount > 0 || _source != null)
            {
                Revision++;
            }

            PatchCount = 0;
            Extent = 0.0;
            _version = -1;
            _source = null;
        }

        /// <summary>Projects every sample to map units and screen pixels for this frame.</summary>
        public void Project(IMapProjection projection)
        {
            Vector3d origin = projection.FrameBodyInRoot;
            for (int i = 0; i < PatchCount; i++)
            {
                Vector3d[] frame = _frame[i];
                Vector3[] map = _map[i];
                Vector2[] screen = _screen[i];
                bool[] visible = _visible[i];
                for (int k = 0; k < _samples; k++)
                {
                    map[k] = projection.ToMap(origin + frame[k]);
                    visible[k] = projection.ToScreen(map[k], out screen[k]);
                }
            }
        }

        /// <summary>
        /// The time on the sampled path nearest <paramref name="cursor"/> within <paramref name="maxPixels"/> (<see cref="PathPicker"/>),
        /// on patches [<paramref name="firstPatch"/>, <paramref name="endPatch"/>); the nearest patch wins.
        /// </summary>
        public bool TryPick(Vector2 cursor, float maxPixels, int firstPatch, int endPatch, out double time, out Vector2 at, out int patchIndex)
        {
            time = double.NaN;
            at = cursor;
            patchIndex = -1;
            float best = float.PositiveInfinity;
            int end = System.Math.Min(endPatch, PatchCount);
            for (int i = System.Math.Max(0, firstPatch); i < end; i++)
            {
                if (PathPicker.TryPick(cursor, _screen[i], _visible[i], _times[i], _samples, maxPixels, out double t, out float d, out Vector2 p) && d < best)
                {
                    best = d;
                    time = t;
                    at = p;
                    patchIndex = i;
                }
            }

            return patchIndex >= 0;
        }

        /// <summary>The screen-space length across patch <paramref name="patch"/>'s samples (the apsis-label clutter rule), pixels.</summary>
        public float ScreenSpan(int patch)
        {
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            for (int k = 0; k < _samples; k++)
            {
                if (_visible[patch][k])
                {
                    min = Vector2.Min(min, _screen[patch][k]);
                    max = Vector2.Max(max, _screen[patch][k]);
                }
            }

            return max.x >= min.x ? Mathf.Max(max.x - min.x, max.y - min.y) : 0f;
        }
    }
}
