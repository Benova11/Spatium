namespace Spatium.Core.Assembly
{
    /// <summary>
    /// What placing the ghost would change (UX §4.1 step 2: <c>+18.1 t · S1 dv 4 012 → 3 744 m/s · TWR 1.38 → 1.29</c>).
    /// When <see cref="Check"/> is not ok, only the check is meaningful. The affected stage is the propulsive stage that
    /// carries the new part until it is dropped (the last one when it is never dropped; the part's own stage for an engine
    /// that forms a new one); −1 when no stage burns before or after.
    /// </summary>
    public readonly struct PlacementPreview
    {
        public PlacementPreview(AttachCheck check, double deltaMass, int affectedStage, double deltaVBefore, double deltaVAfter,
            double twrBefore, double twrAfter, double totalDeltaVBefore, double totalDeltaVAfter)
        {
            Check = check;
            DeltaMass = deltaMass;
            AffectedStage = affectedStage;
            DeltaVBefore = deltaVBefore;
            DeltaVAfter = deltaVAfter;
            TwrBefore = twrBefore;
            TwrAfter = twrAfter;
            TotalDeltaVBefore = totalDeltaVBefore;
            TotalDeltaVAfter = totalDeltaVAfter;
        }

        public AttachCheck Check { get; }
        /// <summary>Vehicle wet mass added, kg (all symmetry copies).</summary>
        public double DeltaMass { get; }
        /// <summary>Index of the affected stage; −1 when none.</summary>
        public int AffectedStage { get; }
        /// <summary>The affected stage's Δv under its condition, m/s, before and after.</summary>
        public double DeltaVBefore { get; }
        public double DeltaVAfter { get; }
        /// <summary>The affected stage's TWR at ignition, before and after.</summary>
        public double TwrBefore { get; }
        public double TwrAfter { get; }
        /// <summary>The vehicle's Δv as configured, m/s, before and after.</summary>
        public double TotalDeltaVBefore { get; }
        public double TotalDeltaVAfter { get; }
    }
}
