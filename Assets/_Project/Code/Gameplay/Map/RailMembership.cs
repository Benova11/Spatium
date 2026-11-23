using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Prediction;
using Spatium.Core.VehicleSystems;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// Which samples of one drawn path lie in a shadow or LOS span (bit 1 shadow, bit 2 LOS), and where each such sample's body was relative to the
    /// draw frame — cached for <see cref="MapSystemsRails"/> and re-taken only when the samples, the spans or the draw frame change (the rails are
    /// re-projected every frame from it, without a span search or an ephemeris call). Buffers allocated once.
    /// </summary>
    sealed class RailMembership
    {
        public const byte Shadow = 1, Loss = 2;

        readonly byte[][] _inside;
        readonly Vector3d[][] _body;
        int _samplesRevision = -1, _spansVersion = -1;
        BodyId _frame;

        public RailMembership(int maxPatches, int samples)
        {
            _inside = new byte[maxPatches][];
            _body = new Vector3d[maxPatches][];
            for (int i = 0; i < maxPatches; i++)
            {
                _inside[i] = new byte[samples];
                _body[i] = new Vector3d[samples];
            }
        }

        /// <summary>The bits of sample <paramref name="sample"/> of patch <paramref name="patch"/>.</summary>
        public byte At(int patch, int sample) => _inside[patch][sample];

        /// <summary>The patch body's position in the draw frame at the sample's time, m (zero when the patch is about the frame's body).</summary>
        public Vector3d BodyAt(int patch, int sample) => _body[patch][sample];

        /// <summary>Re-takes the membership when <paramref name="samples"/>, the spans' version or the frame changed.</summary>
        public void Refresh(MapPathSamples samples, IReadOnlyList<SystemsSpan> spans, IMapSystemsSpans source, BodyId frame, IEphemeris ephemeris)
        {
            if (samples.Revision == _samplesRevision && source.Version == _spansVersion && frame == _frame)
            {
                return;
            }

            _samplesRevision = samples.Revision;
            _spansVersion = source.Version;
            _frame = frame;
            int count = System.Math.Min(samples.PatchCount, _inside.Length);
            for (int i = 0; i < count; i++)
            {
                TrajectoryPatch patch = samples.Patch(i);
                double revolution = source.Revolution(in patch);
                double[] times = samples.Times(i);
                bool other = patch.Body != frame;
                for (int k = 0; k < samples.Samples; k++)
                {
                    double visit = source.NextVisit(revolution, times[k]);
                    byte bits = (byte)((Inside(spans, SystemsSpanKind.Shadow, visit) ? Shadow : 0) | (Inside(spans, SystemsSpanKind.SignalLoss, visit) ? Loss : 0));
                    _inside[i][k] = bits;
                    _body[i][k] = other && bits != 0 ? ephemeris.StateRelativeTo(patch.Body, frame, times[k]).Position : Vector3d.Zero;
                }
            }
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
    }
}
