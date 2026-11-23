namespace Spatium.Core.Flight
{
    /// <summary>
    /// What the next stage request will do and the state of the rules around it (UX return-and-entry §3, §17 <c>staging.*</c>), an
    /// immutable value from <see cref="IStagingReadout"/>. Stages are named by activation index (S = index + 1); their role labels come
    /// from <c>Vehicles.IStageRoles</c>.
    /// </summary>
    public readonly struct StagingNext
    {
        public StagingNext(
            StagingKind kind,
            int activation,
            int igniteStage,
            int droppedStage,
            bool droppedFiring,
            double droppedDeltaV,
            double droppedPropellantFraction,
            bool needsConfirm,
            double confirmLeft,
            double lockoutLeft,
            int lockoutStage,
            bool releasePending,
            bool releases,
            double sinceIgnored)
        {
            Kind = kind;
            Activation = activation;
            IgniteStage = igniteStage;
            DroppedStage = droppedStage;
            DroppedFiring = droppedFiring;
            DroppedDeltaV = droppedDeltaV;
            DroppedPropellantFraction = droppedPropellantFraction;
            NeedsConfirm = needsConfirm;
            ConfirmLeft = confirmLeft;
            LockoutLeft = lockoutLeft;
            LockoutStage = lockoutStage;
            ReleasePending = releasePending;
            Releases = releases;
            SinceIgnored = sinceIgnored;
        }

        /// <summary>No activation left.</summary>
        public static StagingNext None => new StagingNext(StagingKind.None, -1, -1, -1, false, 0, 0, false, 0, 0, -1, false, false, double.PositiveInfinity);

        /// <summary>What the request does (ignite, separate, pair …).</summary>
        public StagingKind Kind { get; }

        /// <summary>The next activation's index; −1 when none is left.</summary>
        public int Activation { get; }

        /// <summary>The activation whose engines the request lights (the next one, or the one after it in a pair); −1 when none.</summary>
        public int IgniteStage { get; }

        /// <summary>The propulsive stage the request drops (its igniting activation); −1 when it drops no engine (a shell) or nothing.</summary>
        public int DroppedStage { get; }

        /// <summary>An engine in the dropped stage is lit now.</summary>
        public bool DroppedFiring { get; }

        /// <summary>The dropped stage's remaining vacuum Δv, m/s (0 when none is dropped).</summary>
        public double DroppedDeltaV { get; }

        /// <summary>The dropped stage's propellant left over its capacity, 0..1.</summary>
        public double DroppedPropellantFraction { get; }

        /// <summary>
        /// The request drops a stage holding more than the settings' propellant fraction, firing or not (UX §3 rule 4, gate B1): the first
        /// request arms it, a second within the window acts.
        /// True while armed too (see <see cref="ConfirmArmed"/>).
        /// </summary>
        public bool NeedsConfirm { get; }

        /// <summary>Time left on an armed confirm, s; 0 when none is armed.</summary>
        public double ConfirmLeft { get; }

        /// <summary>True while a first request has armed the drop: the next request acts.</summary>
        public bool ConfirmArmed => ConfirmLeft > 0;

        /// <summary>Time left in the lock-out, s; 0 when requests are accepted.</summary>
        public double LockoutLeft { get; }

        /// <summary>True while pilot requests are ignored.</summary>
        public bool Locked => LockoutLeft > 0;

        /// <summary>The activation whose engines the lock-out waits on to spool; −1 for a lock-out after a separation.</summary>
        public int LockoutStage { get; }

        /// <summary>A lift-off is lit and the stage below is released once the thrust reaches the release thrust-to-weight (no request needed).</summary>
        public bool ReleasePending { get; }

        /// <summary>The activation also releases launch clamps.</summary>
        public bool Releases { get; }

        /// <summary>Seconds since a pilot request was last ignored in the lock-out (the prompt flashes); +∞ when never.</summary>
        public double SinceIgnored { get; }
    }
}
