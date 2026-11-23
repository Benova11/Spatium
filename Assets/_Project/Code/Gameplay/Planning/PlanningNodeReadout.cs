using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// One node as the map and HUD read it (planning UX §12 <c>nodes[]</c>), owned and refilled by the read model (no allocation
    /// per refresh). SI; absolute times in s since J2000. Core's values, never re-derived here.
    /// </summary>
    public sealed class PlanningNodeReadout
    {
        readonly BurnStageSegment[] _segments;

        public PlanningNodeReadout(int segmentCapacity)
        {
            _segments = new BurnStageSegment[segmentCapacity];
        }

        /// <summary><c>id</c>: the node's id in the plan.</summary>
        public int Id { get; internal set; }

        /// <summary><c>index</c>: time order, 0-based (the UI numbers it from 1; numbers follow moves).</summary>
        public int Index { get; internal set; }

        /// <summary><c>time_s</c>.</summary>
        public double Time { get; internal set; }

        /// <summary>The body whose frame the components are in (the patch it sits on).</summary>
        public BodyId FrameBody { get; internal set; }

        /// <summary><c>dv_prograde_mps</c>.</summary>
        public double Prograde { get; internal set; }

        /// <summary><c>dv_normal_mps</c>.</summary>
        public double Normal { get; internal set; }

        /// <summary><c>dv_radial_mps</c>.</summary>
        public double Radial { get; internal set; }

        /// <summary><c>dv_mps</c>: the total.</summary>
        public double DeltaV { get; internal set; }

        /// <summary>The path reaches the node and Core anchored it (the basis and burn rows below are valid).</summary>
        public bool HasAnchor { get; internal set; }

        /// <summary>The anchor: pre-burn state, basis (the gizmo's handle directions), orbital rate and period.</summary>
        public ManoeuvreAnchor Anchor { get; internal set; }

        /// <summary>The planned Δv as an inertial vector (BCI axes), m/s.</summary>
        public Vector3d InertialDeltaV { get; internal set; }

        /// <summary>Core's burn arithmetic for the node: Δv available, burn time, ignition lead, loss, period share, ignitions.</summary>
        public BurnEstimate Burn { get; internal set; }

        /// <summary>The per-stage split (<c>burn_split[]</c>): the first <see cref="BurnEstimate.SegmentCount"/> entries.</summary>
        public BurnStageSegment[] Segments => _segments;

        /// <summary>Ignition: node time less the half-Δv lead, s since J2000.</summary>
        public double IgnitionTime => Time - (double.IsNaN(Burn.IgnitionLead) ? 0.0 : Burn.IgnitionLead);

        /// <summary>
        /// <c>burn.orient_time_s</c>, <c>burn.engage_by_s</c>, <c>burn.max_turn_rate_rad_s</c> (UX return-and-entry §4): Core's engage-by
        /// for the node from the attitude now.
        /// </summary>
        public NodeEngage Engage { get; internal set; } = NodeEngage.Unknown;

        /// <summary>The node's state (UX §3.5), from Core's classifier.</summary>
        public ManoeuvreNodeState State { get; internal set; }

        /// <summary>The ±1 orbit buttons apply: the path the node sits on is closed.</summary>
        public bool OnClosedPath => HasAnchor && !double.IsInfinity(Anchor.Period) && !double.IsNaN(Anchor.Period);

        /// <summary><c>result</c>: the post-burn conic and the encounter before the next node, from Core.</summary>
        public NodeResult Result { get; } = new NodeResult();
    }
}
