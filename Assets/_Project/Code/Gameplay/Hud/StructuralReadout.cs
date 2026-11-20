using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The HUD's structural read-out, taken from the simulation's structural model (ADR-0018). The joint is named after the
    /// part on its child side by the HUD's one label rule (<see cref="IHudPartQuery.Label"/>, the words the structural
    /// failure alert uses too): a cached instance per part kind, so the HUD's by-reference comparison holds and nothing is
    /// allocated per frame.
    /// </summary>
    public sealed class StructuralReadout : IStructuralReadout
    {
        readonly IStructureReader _structure;
        readonly IUniverseReader _universe;
        readonly IHudPartQuery _parts;

        public StructuralReadout(IStructureReader structure, IUniverseReader universe, IHudPartQuery parts)
        {
            _structure = structure;
            _universe = universe;
            _parts = parts;
        }

        public bool TryRead(VehicleId vehicle, out StructuralReading reading)
        {
            if (!_structure.TryGet(vehicle, out StructureReadout readout) || !readout.IsLoaded
                || !_universe.TryGetVehicle(vehicle, out IVehicleReader owner))
            {
                reading = default;
                return false;
            }

            ConnectionLoad worst = readout.Worst;
            IPartReader child = FindPart(owner, worst.ChildPartInstanceId);
            string connection = child != null ? _parts.Label(child) : string.Empty;
            reading = new StructuralReading(readout.FailureUtilisation, readout.DesignLimitUtilisation, connection, LoadComponentLabels.For(worst.Governing), readout.Peak.Utilisation);
            return true;
        }

        static IPartReader FindPart(IVehicleReader vehicle, int instanceId)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (vehicle.Parts[i].InstanceId == instanceId)
                {
                    return vehicle.Parts[i];
                }
            }

            return null;
        }
    }
}
