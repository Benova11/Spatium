namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Predicted connection loads at the reference cases (<see cref="LoadCaseKind"/>), by the flight's
    /// <c>IStructuralModel</c> on detached vehicle states carrying each case's forces.
    /// </summary>
    public interface IDesignLoads
    {
        /// <summary>The loads of <paramref name="vehicle"/> with its stage figures <paramref name="performance"/>; empty without a vehicle.</summary>
        LoadPrediction Predict(DesignVehicle vehicle, StagePerformance performance);
    }
}
