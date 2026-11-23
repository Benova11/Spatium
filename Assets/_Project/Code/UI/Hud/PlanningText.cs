using Spatium.Core.Planning;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The planning tools' words (planning UX §2–§5, §8), in one home: the map's labels, the node panel, the object card, the
    /// HUD's TARGET and BURN blocks, the ORBIT block's SOI row and the warp ladder's <c>next:</c> line. Numbers arrive already
    /// formatted (value + unit, from <c>IUnitFormatter</c>); callers build a string only when a quoted value changed.
    /// </summary>
    public static class PlanningText
    {
        public const string Separator = " · ";
        public const string Target = "TARGET";
        public const string ReferenceBody = " - reference body";
        public const string Distance = "DIST";
        public const string RelativeInclination = "REL INC";
        public const string Phase = "PHASE";
        public const string RelativeAscendingNode = "REL AN";
        public const string RelativeDescendingNode = "REL DN";
        public const string PlanTag = "PLAN";
        public const string PathTag = "PATH";
        public const string Burn = "BURN";
        public const string IgnitionIn = "IGN IN";
        public const string Remaining = "rem";
        public const string Soi = "SOI";
        public const string SoiExit = "SOI exit";
        public const string VInfinity = "v∞";
        public const string Next = "next:";
        public const string Manoeuvre = "MANOEUVRE";
        public const string Result = "RESULT";
        public const string Reset = "Reset";
        public const string Delete = "Delete  Del";
        public const string WarpToNode = "Warp to node  ;";
        public const string OrbitEarlier = "−1 orbit";
        public const string OrbitLater = "+1 orbit";
        public const string OpenPath = "Path is open (escape) - no next orbit";
        public const string Focus = "Focus";
        public const string SetTarget = "Set as target  Y";
        public const string ClearTarget = "Clear target";
        public const string Radius = "RADIUS";
        public const string AddManoeuvre = "B  add manoeuvre";
        public const string HalfDeltaV = "(half the dv before the node)";
        public const string FiniteBurn = "finite burn, ";
        public const string OfTheOrbit = " of the orbit";
        public const string FreeReturn = " - free return";
        public const string NoReturn = " - no return";
        public const string TooSteep = " - returns to atmosphere (too steep)";
        public const string TooShallow = " - returns to atmosphere (too shallow)";
        public const string Captures = " - returns to atmosphere (captured)";

        /// <summary>The return row's verdict: "free return" only inside the entry corridor (brief §C, NASA TN D-6725).</summary>
        public static string ReturnFit(EntryCorridorFit fit) => fit switch
        {
            EntryCorridorFit.InCorridor => FreeReturn,
            EntryCorridorFit.TooSteep => TooSteep,
            EntryCorridorFit.TooShallow => TooShallow,
            EntryCorridorFit.Captures => Captures,
            _ => NoReturn,
        };
        public const string Retrograde = " retrograde";
        public const string Arrow = " -> ";
        public const string ComputingTag = "computing";
        public const string Unlimited = "unlimited";
        public const string Missing = "—";

        /// <summary>The node panel's state tag (UX §3.5): <c>NEXT</c>, <c>BURNING</c>; empty for PLANNED; the timed tags are built by the presenter.</summary>
        public static string StateTag(ManoeuvreNodeState state) => state switch
        {
            ManoeuvreNodeState.Next => "NEXT",
            ManoeuvreNodeState.Imminent => "IGN IN",
            ManoeuvreNodeState.Missed => "MISSED",
            ManoeuvreNodeState.Invalid => "INVALID",
            ManoeuvreNodeState.Burning => "BURNING",
            ManoeuvreNodeState.Done => "DONE",
            _ => string.Empty,
        };

        /// <summary>The map node glyph's style class per state (UX §3.5: accent 60 % / 100 %, filled, tertiary, crossed).</summary>
        public static string StateClass(ManoeuvreNodeState state) => state switch
        {
            ManoeuvreNodeState.Next => "marker--node-next",
            ManoeuvreNodeState.Imminent => "marker--node-imminent",
            ManoeuvreNodeState.Missed => "marker--node-missed",
            ManoeuvreNodeState.Invalid => "marker--node-invalid",
            ManoeuvreNodeState.Burning => "marker--node-burning",
            ManoeuvreNodeState.Done => "marker--node-done",
            _ => "marker--node",
        };

        /// <summary>The ladder's line on a powered landing (review N6): <c>next: touchdown est. (Moon) in 0m 07s</c>.</summary>
        public static string TouchdownEstimate(string body, string inTime) => Next + " touchdown est. (" + body + ") in " + inTime;

        /// <summary>The node panel's engage-by row (UX return-and-entry §4): <c>engage EXEC in 6m 10s - turning takes 18m at 0.17 deg/s</c>.</summary>
        public static string EngageBy(string inTime, string turn, string degreesPerSecond) =>
            "engage EXEC in " + inTime + " - turning takes " + turn + " at " + degreesPerSecond + " deg/s";

        /// <summary>Past engage-by: <c>too late for EXEC - turning takes 18m; move the node later (=) or burn by hand</c>.</summary>
        public static string EngageLate(string turn) => "too late for EXEC - turning takes " + turn + "; move the node later (=) or burn by hand";

        /// <summary>The burn block's countdown to engage-by (UX return-and-entry §4): <c>ENGAGE EXEC in 4m 00s</c>.</summary>
        public static string EngageIn(string inTime) => "ENGAGE EXEC in " + inTime;

        /// <summary><c>MISSED 42s ago - drag to a later time or delete</c>.</summary>
        public static string Missed(string ago) => "MISSED " + ago + " ago - drag to a later time or delete";

        /// <summary><c>Path ends before this node - impact (Moon) in 2d 16h</c> (or without the impact clause).</summary>
        public static string Invalid(string impactBody, string impactIn) =>
            string.IsNullOrEmpty(impactBody) ? "Path ends before this node" : "Path ends before this node - impact (" + impactBody + ") in " + impactIn;

        /// <summary><c>Manoeuvre 1 needs 3 412 m/s - 212 m/s more than the vehicle has (S3, S5)</c>.</summary>
        public static string Shortfall(int number, string needs, string more, string stages) =>
            "Manoeuvre " + number + " needs " + needs + " m/s - " + more + " m/s more than the vehicle has" + (string.IsNullOrEmpty(stages) ? string.Empty : " (" + stages + ")");

        /// <summary><c>Burn 32m is 35% of the orbit - the result will differ from the plan; split it into two burns</c>.</summary>
        public static string LongBurn(string burn, string percent) =>
            "Burn " + burn + " is " + percent + "% of the orbit - the result will differ from the plan; split it into two burns";

        /// <summary>
        /// The burn crosses a stage (UX return-and-entry §3, N16): <c>staging at +4s: S4 CORE 98 m/s, then S7 TLI - one SPACE press</c>.
        /// </summary>
        public static string StagingPair(string after, string first, string firstDv, string next) =>
            "staging at +" + after + ": " + first + " " + firstDv + ", then " + next + " - one SPACE press";

        /// <summary><c>Moon at SOI entry, 2d 14h</c> / <c>Moon at CA, 2d 22h</c>.</summary>
        public static string Ghost(string body, bool closestApproach, string when) => body + (closestApproach ? " at CA " : " at SOI ") + when;

        /// <summary>
        /// The next event's words under the ladder (UX gate B3): <c>next: SOI Moon in 2d 14h</c>, <c>next: node 1 in 42m</c>,
        /// <c>next: entry interface in 7m 59s</c>, <c>next: splashdown est. in 0m 25s</c>.
        /// </summary>
        public static string NextEvent(NextEventLineKind kind, string body, int node, string inTime) => kind switch
        {
            NextEventLineKind.Node => Next + " node " + node + " in " + inTime,
            NextEventLineKind.ReferenceChange => Next + " SOI " + body + " in " + inTime,
            NextEventLineKind.Periapsis => Next + " Pe (" + body + ") in " + inTime,
            NextEventLineKind.Impact => Next + " impact (" + body + ") in " + inTime,
            NextEventLineKind.EngageBy => Next + " engage EXEC (node " + node + ") in " + inTime,
            NextEventLineKind.Touchdown => TouchdownEstimate(body, inTime),
            NextEventLineKind.EntryInterface => Next + " entry interface in " + inTime,
            NextEventLineKind.Splashdown => Next + " splashdown est. in " + inTime,
            NextEventLineKind.LaunchWindow => Next + " launch window (" + body + ") in " + inTime,
            // UX living-vehicle §3: the systems' pass-through events.
            NextEventLineKind.Eclipse => body.Length > 0 ? Next + " eclipse (" + body + ") in " + inTime : Next + " eclipse in " + inTime,
            NextEventLineKind.Sunrise => Next + " sunrise in " + inTime,
            NextEventLineKind.SignalLoss => Next + " LOS in " + inTime,
            NextEventLineKind.SignalAcquisition => Next + " AOS in " + inTime,
            _ => string.Empty,
        };
    }
}
