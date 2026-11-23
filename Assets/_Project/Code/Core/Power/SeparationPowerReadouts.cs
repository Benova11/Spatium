using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Power
{
    /// <summary>
    /// The power verdict on a separation (UX living-vehicle §6.2, the jettison confirm): what is left of the vehicle once activation
    /// <c>activation</c> fires, flown alone from now on its own battery — <see cref="IPowerReadouts.CapsuleAlone"/> on the parts the activation keeps.
    /// </summary>
    public interface ISeparationPowerReadouts
    {
        /// <summary>False when the vehicle is unknown or nothing would be left.</summary>
        bool TryGetAfter(VehicleId vehicle, int activation, double interfaceTime, double splashTime, double recoveryWait, out CapsuleAlonePower power);
    }

    /// <summary>The reference <see cref="ISeparationPowerReadouts"/>: the stage stack's drop rule picks the parts kept (one home).</summary>
    public sealed class SeparationPowerReadouts : ISeparationPowerReadouts
    {
        readonly UniverseState _universe;
        readonly IStageStack _stages;
        readonly IPowerReadouts _power;
        readonly List<int> _kept = new List<int>();
        int[] _drops = new int[64];

        public SeparationPowerReadouts(UniverseState universe, IStageStack stages, IPowerReadouts power)
        {
            _universe = universe;
            _stages = stages;
            _power = power;
        }

        public bool TryGetAfter(VehicleId id, int activation, double interfaceTime, double splashTime, double recoveryWait, out CapsuleAlonePower power)
        {
            power = default;
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return false;
            }

            if (_drops.Length < vehicle.Parts.Count)
            {
                _drops = new int[vehicle.Parts.Count * 2];
            }

            _stages.DropActivations(vehicle, _drops);
            _kept.Clear();
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_drops[i] > activation)
                {
                    _kept.Add(vehicle.Parts[i].InstanceId);
                }
            }

            if (_kept.Count == 0)
            {
                return false;
            }

            power = _power.CapsuleAlone(id, _kept, _universe.Time, interfaceTime, splashTime, recoveryWait);
            return true;
        }
    }
}
