namespace Spatium.Core.Flight
{
    /// <summary>
    /// The staging rules' memory on one vehicle (<c>VehicleState.Staging</c>; <b>saved</b>, see <see cref="FlightProgramState"/>'s
    /// list): the lock-out after the last ignition or separation, an armed confirm-to-drop, and the ignition a staging pair still
    /// owes (<see cref="StagingRules"/>). Times are simulation time, s. A piece split off starts with a fresh one.
    /// </summary>
    public sealed class StagingState
    {
        /// <summary>No time: nothing locked, armed or ignored yet.</summary>
        public const double Never = double.NegativeInfinity;

        /// <summary>Pilot stage requests are ignored before this time (the lock-out after the last activation).</summary>
        public double LockoutUntil { get; set; } = Never;

        /// <summary>The activation whose engines the lock-out waits for to spool; −1 when the lock-out follows a separation alone.</summary>
        public int LockoutStage { get; set; } = -1;

        /// <summary>The activation a first request armed to drop a firing stage (the second request acts); −1 when none is armed.</summary>
        public int ConfirmActivation { get; set; } = -1;

        /// <summary>The armed confirm lapses after this time.</summary>
        public double ConfirmUntil { get; set; } = Never;

        /// <summary>The ignition a staging pair still owes (the activation to fire once the rule allows); −1 when none.</summary>
        public int PairActivation { get; set; } = -1;

        /// <summary>
        /// A lift-off in progress: the separation that releases the stage left on the ground, fired once the lit upper stage's thrust
        /// reaches the release thrust-to-weight; −1 when none.
        /// </summary>
        public int ReleaseActivation { get; set; } = -1;

        /// <summary>When a pilot request was last ignored inside the lock-out (the prompt flashes).</summary>
        public double IgnoredAt { get; set; } = Never;

        /// <summary>Forgets an armed confirm, an owed ignition and a pending release (the stage list changed under them).</summary>
        public void ClearPending()
        {
            ConfirmActivation = -1;
            ConfirmUntil = Never;
            PairActivation = -1;
            ReleaseActivation = -1;
        }
    }
}
