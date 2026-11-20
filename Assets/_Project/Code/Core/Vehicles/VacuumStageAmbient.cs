namespace Spatium.Core.Vehicles
{
    /// <summary>Every stage in vacuum (the flight read-outs' convention).</summary>
    public sealed class VacuumStageAmbient : IStageAmbient
    {
        public static readonly VacuumStageAmbient Instance = new VacuumStageAmbient();

        public double PressureFor(int activation) => 0;
    }
}
