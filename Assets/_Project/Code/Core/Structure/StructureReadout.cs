namespace Spatium.Core.Structure
{
    /// <summary>
    /// A vehicle's structural state for read-outs (HUD load-margin bar and cautions): the worst-utilised connection of the
    /// last evaluated step, how many connections were evaluated, and the flight's peak.
    /// </summary>
    public readonly struct StructureReadout
    {
        public StructureReadout(bool isLoaded, ConnectionLoad worst, int connectionCount, StructuralPeak peak)
        {
            IsLoaded = isLoaded;
            Worst = worst;
            ConnectionCount = connectionCount;
            Peak = peak;
        }

        /// <summary>
        /// True when loads were computed in the vehicle's last step (off rails, at least one connection). False on rails
        /// (coasting: no loads), destroyed, or a single part; <see cref="Worst"/> is then default.
        /// </summary>
        public bool IsLoaded { get; }

        /// <summary>The connection with the highest <see cref="ConnectionLoad.Utilisation"/>.</summary>
        public ConnectionLoad Worst { get; }

        /// <summary>The worst connection's load over its failure load (1: it breaks).</summary>
        public double FailureUtilisation => Worst.Utilisation;

        /// <summary>
        /// The worst connection's load over its design limit (failure / 1.4, <see cref="StructuralLimitRules.UltimateFactor"/>):
        /// a caution belongs above 1, well before <see cref="FailureUtilisation"/> reaches 1.
        /// </summary>
        public double DesignLimitUtilisation => Worst.DesignLimitUtilisation;

        /// <summary>Number of connections evaluated (the vehicle's part count − 1 while loaded).</summary>
        public int ConnectionCount { get; }

        /// <summary>The highest utilisation flown through so far (saved with the vehicle).</summary>
        public StructuralPeak Peak { get; }
    }
}
