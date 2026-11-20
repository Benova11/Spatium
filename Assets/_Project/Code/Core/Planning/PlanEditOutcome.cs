namespace Spatium.Core.Planning
{
    /// <summary>What a plan edit did (UX §3.1–3.2: refusals the panel explains).</summary>
    public enum PlanEditOutcome
    {
        /// <summary>The edit was applied (see <see cref="PlanEditResult.Clamped"/> and <see cref="PlanEditResult.Reanchored"/>).</summary>
        Applied = 0,

        /// <summary>No such vehicle.</summary>
        NoVehicle = 1,

        /// <summary>No node with that id in the plan.</summary>
        NoNode = 2,

        /// <summary>The vehicle has no trajectory to plan on (landed, held, destroyed) — UX §13 "Landed - no trajectory".</summary>
        NoTrajectory = 3,

        /// <summary>The time is before the present.</summary>
        InPast = 4,

        /// <summary>The predicted path ends before that time (impact, patch limit or horizon): nothing to anchor the node on.</summary>
        BeyondPath = 5,

        /// <summary>±1 orbit on an open path (escape or hyperbola) — UX §3.2 "Path is open (escape) - no next orbit".</summary>
        OpenPath = 6,

        /// <summary>A non-finite value.</summary>
        Invalid = 7,

        /// <summary>An add within <see cref="PlanningSettings.MinimumNodeSeparation"/> of an existing node (S4 review finding 13).</summary>
        TooClose = 8,

        /// <summary>A move boxed in between its neighbours (less than two separations apart): nothing changed.</summary>
        NoRoom = 9,

        /// <summary>EXEC is burning this node: "Disengage or finish the burn to edit" (UX §3.5 BURNING).</summary>
        Burning = 10,
    }
}
