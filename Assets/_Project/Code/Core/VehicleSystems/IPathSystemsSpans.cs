using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Comms;
using Spatium.Core.Prediction;
using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>What a span along a path is (UX living-vehicle §3: the map's shadow and LOS rails).</summary>
    public enum SystemsSpanKind
    {
        /// <summary>In a body's shadow (B-§1 cylinder).</summary>
        Shadow = 0,
        /// <summary>No station in view: the Moon in the way, or none above its mask (B-§3).</summary>
        SignalLoss = 1,
    }

    /// <summary>One shadow or LOS interval along a predicted path: [<see cref="Start"/>, <see cref="End"/>] s since J2000 and the body behind it.</summary>
    public readonly struct SystemsSpan
    {
        public SystemsSpan(SystemsSpanKind kind, double start, double end, BodyId body, bool cutStart = false, bool cutEnd = false)
        {
            CutStart = cutStart;
            CutEnd = cutEnd;
            Kind = kind;
            Start = start;
            End = end;
            Body = body;
        }

        public SystemsSpanKind Kind { get; }
        public double Start { get; }
        public double End { get; }

        /// <summary>The shadow's body, or the body hiding every station (<see cref="BodyId.None"/>: simply no station above its mask).</summary>
        public BodyId Body { get; }

        public double Duration => End - Start;

        /// <summary>The span was already open where the search began (its start is the window's, not an entry).</summary>
        public bool CutStart { get; }

        /// <summary>The span was still open where the search ended (its end is the window's or the patch's, not an exit).</summary>
        public bool CutEnd { get; }
    }

    /// <summary>
    /// The shadow and LOS intervals along a predicted patch (UX living-vehicle §3 rails; §15 <c>shadow_spans[]</c>, <c>los_spans[]</c>): the vehicle as it
    /// is now (antennas, attitude, bus) flown along the patch's conic, searched like the systems rules search (<see cref="TransitionSearch"/>, 72
    /// samples per revolution, bisected to the tolerance). Read-only; not for every frame (the map caches per prediction).
    /// </summary>
    public interface IPathSystemsSpans
    {
        /// <summary>
        /// Appends to <paramref name="into"/> the shadow spans, then the LOS spans, of <paramref name="vehicle"/> on <paramref name="patch"/> over
        /// [<paramref name="from"/>, <paramref name="to"/>] clipped to the patch (a closed orbit's patch only at its start: its conic repeats); a span open at either end is cut there. Nothing for an unknown vehicle.
        /// </summary>
        void Spans(VehicleId vehicle, in TrajectoryPatch patch, double from, double to, List<SystemsSpan> into);

        /// <summary>Where the state the map shows comes from now (brief §4): <see cref="StateSource.Tracked"/> with a link, else on board.</summary>
        StateSource SourceNow(VehicleId vehicle);
    }
}
