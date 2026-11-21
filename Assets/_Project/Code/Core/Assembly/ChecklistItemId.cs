namespace Spatium.Core.Assembly
{
    /// <summary>The launch-readiness checks (UX §9), stable ids — the UI's text table keys on them.</summary>
    public enum ChecklistItemId
    {
        // Blockers.
        /// <summary>No command part in the vehicle.</summary>
        NoCommandPart = 1,
        /// <summary>No engine ignites in S1 (values: none).</summary>
        NoEngineInFirstStage = 2,
        /// <summary>Lift-off TWR below 1 at the launch surface (values: twr, stage).</summary>
        LiftOffTwrBelowOne = 3,
        /// <summary>Parts not connected to the vehicle (values: count; parts: the loose ones).</summary>
        LooseParts = 4,
        /// <summary>The stage list is empty.</summary>
        EmptyStaging = 5,
        /// <summary>More parts than the limit (values: count, limit).</summary>
        PartLimitExceeded = 6,
        /// <summary>A part definition no longer exists (parts: its placeholders).</summary>
        MissingPart = 7,

        // Cautions and advisories.
        /// <summary>Caution: Δv as configured short of the target (values: delta_v, shortfall).</summary>
        DeltaVShortOfTarget = 20,
        /// <summary>
        /// The CoP is ahead of the CoM (values: cop_margin (m, negative), aero_moment, gimbal_moment, control_margin):
        /// advisory when the gimbals hold it at max-Q, caution when they cannot.
        /// </summary>
        CentreOfPressureAhead = 21,
        /// <summary>
        /// Caution: a connection predicted to fail, at or above 100 % of its failure limit (values: utilisation,
        /// design_utilisation, case, stage, component, acceleration_limit — the case's acceleration when the ascent program's
        /// limit set it, else 0).
        /// </summary>
        ConnectionOverLimit = 22,
        /// <summary>
        /// Caution: a connection predicted over its design limit (failure / <c>StructuralLimitRules.UltimateFactor</c>, i.e. from
        /// ≈ 71 % of failure) but below failure (values as above).
        /// </summary>
        ConnectionOverDesignLimit = 23,
        /// <summary>Caution: an engine with no propellant it can reach (parts: the engines).</summary>
        EngineWithoutPropellant = 24,
        /// <summary>
        /// Caution: the lift-off thrust line misses the CoM by more than the gimbal range (values: offset, gimbal_range); not
        /// raised when S1 ignites no engine (that blocker covers it).
        /// </summary>
        UnbalancedThrust = 25,
        /// <summary>A staging check (<see cref="ChecklistItem.StagingCheck"/>; severity as the check's).</summary>
        StagingIssue = 26,
        /// <summary>Advisory: taller than the hall (values: height, hall_height).</summary>
        TallerThanHall = 27,
        /// <summary>
        /// Advisory: a connection within its design limit only because the ascent program throttles a stage's burnout to its
        /// acceleration limit (parts: parent, child; values: stage, acceleration_at_limit, acceleration_limit, component).
        /// </summary>
        ConnectionHeldByAccelerationLimit = 28,
        /// <summary>
        /// Caution: an ascent stage after lift-off (up to the payload marker) lights with T/W below
        /// <see cref="AssemblySettings.WeakStageThrustToWeight"/> in launch-body surface g (values: stage, twr, limit).
        /// </summary>
        WeakAscentStage = 29,
        /// <summary>
        /// Caution: the lift-off T/W lies below the ascent-loss estimate's floor (<see cref="AscentLossModel"/>): the ascent leg
        /// shows only a lower bound (values: twr, limit).
        /// </summary>
        AscentEstimateOutOfRange = 30,
    }
}
