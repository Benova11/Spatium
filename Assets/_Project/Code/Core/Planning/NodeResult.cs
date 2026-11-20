using Spatium.Core.Bodies;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// What one node leads to (UX §3.4 RESULT, §12 <c>nodes[].result</c>), filled by <see cref="IEncounterAnalysis.ResultOf"/>
    /// into a caller-owned instance: the post-burn conic and the encounter on the path after the node and before the next one.
    /// </summary>
    public sealed class NodeResult
    {
        /// <summary>The node's index in the prediction's node list.</summary>
        public int NodeIndex { get; internal set; } = -1;

        /// <summary>The path reaches the node (else every other field is empty: the node is INVALID).</summary>
        public bool Reached { get; internal set; }

        /// <summary><c>result.body_id</c>: the body of the post-burn conic.</summary>
        public BodyId Body { get; internal set; }

        /// <summary>The post-burn conic is bound (e &lt; 1).</summary>
        public bool IsClosed { get; internal set; }

        /// <summary><c>result.ap_alt_m</c>: apoapsis altitude above the datum, m (+∞ when open).</summary>
        public double ApoapsisAltitude { get; internal set; } = double.NaN;

        /// <summary><c>result.pe_alt_m</c>: periapsis altitude above the datum, m.</summary>
        public double PeriapsisAltitude { get; internal set; } = double.NaN;

        /// <summary><c>result.inc_rad</c>: inclination to the body's equator, rad.</summary>
        public double Inclination { get; internal set; } = double.NaN;

        /// <summary><c>result.v_inf_mps</c>: hyperbolic excess speed, m/s; NaN when bound.</summary>
        public double VInfinity { get; internal set; } = double.NaN;

        /// <summary><c>result.encounter</c>: the encounter between this node and the next.</summary>
        public EncounterReadout Encounter { get; } = new EncounterReadout();

        /// <summary>Resets to "not reached".</summary>
        public void Clear()
        {
            NodeIndex = -1;
            Reached = false;
            Body = BodyId.None;
            IsClosed = false;
            ApoapsisAltitude = PeriapsisAltitude = Inclination = VInfinity = double.NaN;
            Encounter.Clear();
        }
    }
}
