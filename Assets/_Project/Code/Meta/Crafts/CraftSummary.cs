namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// The figures a craft list card shows (UX §11), written into the file at save from the analysis read-out so the list
    /// never has to analyse a vehicle. Informational: a loaded design is re-analysed, never trusted to these.
    /// </summary>
    public readonly struct CraftSummary
    {
        public CraftSummary(int partCount, double height, double massWet, double deltaVVacuum)
        {
            PartCount = partCount;
            Height = height;
            MassWet = massWet;
            DeltaVVacuum = deltaVVacuum;
        }

        public int PartCount { get; }
        /// <summary>m.</summary>
        public double Height { get; }
        /// <summary>Lift-off mass, kg.</summary>
        public double MassWet { get; }
        /// <summary>m/s.</summary>
        public double DeltaVVacuum { get; }
    }
}
