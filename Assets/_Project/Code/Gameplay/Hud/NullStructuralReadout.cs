using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>The <see cref="IStructuralReadout"/> while no structural model is wired: no vehicle has known loads.</summary>
    public sealed class NullStructuralReadout : IStructuralReadout
    {
        public bool TryRead(VehicleId vehicle, out StructuralReading reading)
        {
            reading = default;
            return false;
        }
    }
}
