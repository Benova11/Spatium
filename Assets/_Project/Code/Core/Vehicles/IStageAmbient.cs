namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The ambient pressure each stage's engines are figured against by <see cref="IStageStack"/> (vacuum in flight; the
    /// assembly screen's per-stage condition at design time).
    /// </summary>
    public interface IStageAmbient
    {
        /// <summary>Ambient pressure, Pa, for the stage lit by activation <paramref name="activation"/> (−1: engines lit before).</summary>
        double PressureFor(int activation);
    }
}
