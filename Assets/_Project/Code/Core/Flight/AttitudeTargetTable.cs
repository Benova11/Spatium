using System;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The attitude-mode table. Directions come from the vehicle's BCI state vector: prograde = velocity, normal = r × v,
    /// radial out = in-plane, perpendicular to velocity, away from the body (near the surface this is the inertial
    /// frame's prograde; a surface-relative mode joins with the atmosphere). The entry mode reads the air-relative flow
    /// (<see cref="IFlightConditions"/>) and the centre of mass (<see cref="IMassProperties"/>).
    /// </summary>
    public sealed class AttitudeTargetTable : IAttitudeTargetTable
    {
        readonly IAttitudeTarget[] _targets;

        public AttitudeTargetTable(IFlightConditions conditions, IMassProperties mass, Simulation.UniverseState universe, VehicleSystems.ISunlight sunlight)
        {
            var prograde = new ProgradeDirection();
            var normal = new NormalDirection();
            var radialOut = new RadialOutDirection();
            var hold = new HoldDirectionSource();

            _targets = new IAttitudeTarget[Enum.GetValues(typeof(AttitudeMode)).Length];
            _targets[(int)AttitudeMode.Free] = new FreeAttitude();
            _targets[(int)AttitudeMode.StabilityAssist] = new StabilityAssistAttitude();
            _targets[(int)AttitudeMode.Prograde] = new PointAlongAttitude(prograde, 1);
            _targets[(int)AttitudeMode.Retrograde] = new PointAlongAttitude(prograde, -1);
            _targets[(int)AttitudeMode.Normal] = new PointAlongAttitude(normal, 1);
            _targets[(int)AttitudeMode.AntiNormal] = new PointAlongAttitude(normal, -1);
            _targets[(int)AttitudeMode.RadialOut] = new PointAlongAttitude(radialOut, 1);
            _targets[(int)AttitudeMode.RadialIn] = new PointAlongAttitude(radialOut, -1);
            _targets[(int)AttitudeMode.Manoeuvre] = new PointAlongAttitude(hold, 1);
            _targets[(int)AttitudeMode.HoldDirection] = new PointAlongAttitude(hold, 1);
            _targets[(int)AttitudeMode.Entry] = new EntryAttitude(conditions, mass);
            _targets[(int)AttitudeMode.EntrySpin] = new EntrySpinAttitude();
            _targets[(int)AttitudeMode.Sun] = new SunAttitude(universe, sunlight);

            for (int i = 0; i < _targets.Length; i++)
            {
                if (_targets[i] == null)
                {
                    throw new InvalidOperationException($"Attitude mode {(AttitudeMode)i} has no entry in the table.");
                }
            }
        }

        public IAttitudeTarget For(AttitudeMode mode)
        {
            int index = (int)mode;
            return index >= 0 && index < _targets.Length ? _targets[index] : _targets[(int)AttitudeMode.Free];
        }
    }
}
