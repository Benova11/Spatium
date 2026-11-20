using Spatium.Core.Structure;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>The HUD's structural read-out, taken from the simulation's structural model (ADR-0018).</summary>
    public sealed class StructuralReadout : IStructuralReadout
    {
        readonly IStructureReader _structure;

        public StructuralReadout(IStructureReader structure)
        {
            _structure = structure;
        }

        public bool TryRead(VehicleId vehicle, out StructuralReading reading)
        {
            if (!_structure.TryGet(vehicle, out StructureReadout readout) || !readout.IsLoaded)
            {
                reading = default;
                return false;
            }

            ConnectionLoad worst = readout.Worst;
            // The joint is named after the part on its child side: "interstage", "tank"…
            reading = new StructuralReading(worst.Utilisation, worst.ChildName, LoadComponentLabels.For(worst.Governing), readout.Peak.Utilisation);
            return true;
        }
    }
}
