namespace Spatium.Core.Assembly
{
    /// <summary>The engineering centres of a design's vehicle (rules stated on <see cref="CentresReadout"/>).</summary>
    public interface IDesignCentres
    {
        /// <summary>The centres of <paramref name="vehicle"/> with its stage figures <paramref name="performance"/>; null without a vehicle.</summary>
        CentresReadout Evaluate(DesignVehicle vehicle, StagePerformance performance);
    }
}
