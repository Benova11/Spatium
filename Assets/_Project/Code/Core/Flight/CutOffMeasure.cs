namespace Spatium.Core.Flight
{
    /// <summary>What an EXEC burn cut off on (<see cref="ProgramReport.CutOff"/>; the HUD labels its residuals by it).</summary>
    public enum CutOffMeasure
    {
        /// <summary>Not an EXEC cut-off (another outcome or program).</summary>
        None,

        /// <summary>Δv_go along the node vector: the vector residual is the cut-off's error.</summary>
        Vector,

        /// <summary>The planned post-node orbital energy: the energy residual is the cut-off's error; the vector residual is deliberate.</summary>
        Energy,
    }
}
