namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// A vehicle's structural load as the HUD shows it: the most loaded connection, the load component that governs it and
    /// how much of its limit it uses. Utilisation is load / limit (0 unloaded, 1 at the limit, above 1 breaking).
    /// </summary>
    public readonly struct StructuralReading
    {
        public StructuralReading(double worstUtilisation, string connection, string component, double peakUtilisation)
        {
            WorstUtilisation = worstUtilisation;
            Connection = connection ?? string.Empty;
            Component = component ?? string.Empty;
            PeakUtilisation = peakUtilisation;
        }

        /// <summary>The highest load / limit over the vehicle's connections now, 0…</summary>
        public double WorstUtilisation { get; }

        /// <summary>
        /// Where that is, for the alert line: a lower-case part label, e.g. <c>interstage</c>. A stable string instance while
        /// the connection is the same (the HUD compares by reference to avoid rebuilding text).
        /// </summary>
        public string Connection { get; }

        /// <summary>
        /// The governing load component, lower case — <c>compression</c>, <c>tension</c>, <c>shear</c>, <c>bending</c>,
        /// <c>torsion</c> (<see cref="LoadComponentLabels"/>; stable instances).
        /// </summary>
        public string Component { get; }

        /// <summary>The highest worst-connection utilisation of the flight so far, 0…</summary>
        public double PeakUtilisation { get; }
    }
}
