using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>One family of appendages (the solar wings, or the high-gain antenna) as read out (UX living-vehicle §2.3, §4).</summary>
    public readonly struct AppendageFamily
    {
        public AppendageFamily(int count, int deployed, DeployTarget target, double motionLeft, DeployRefusal refusal, double loadLimit)
        {
            Count = count;
            Deployed = deployed;
            Target = target;
            MotionLeft = motionLeft;
            Refusal = refusal;
            LoadLimit = loadLimit;
        }

        /// <summary>How many the vehicle carries (0: none).</summary>
        public int Count { get; }

        /// <summary>How many are fully deployed now.</summary>
        public int Deployed { get; }

        /// <summary>Where the family is going (deployed when any is).</summary>
        public DeployTarget Target { get; }

        /// <summary>Seconds until the longest motion in progress ends (0 at rest).</summary>
        public double MotionLeft { get; }

        /// <summary>Why a deploy command would be refused now (<see cref="DeployRefusal.None"/>: it would act).</summary>
        public DeployRefusal Refusal { get; }

        /// <summary>The lowest load limit of the family, m/s² (+∞ for none).</summary>
        public double LoadLimit { get; }

        public bool Moving => MotionLeft > 0;
    }

    /// <summary>The wings and the antenna with the vehicle's sensed acceleration (the refusal's number), m/s².</summary>
    public readonly struct AppendageReadout
    {
        public AppendageReadout(in AppendageFamily wings, in AppendageFamily antenna, double sensedAcceleration)
        {
            Wings = wings;
            Antenna = antenna;
            SensedAcceleration = sensedAcceleration;
        }

        public AppendageFamily Wings { get; }
        public AppendageFamily Antenna { get; }
        public double SensedAcceleration { get; }
    }

    /// <summary>The appendages' read-out for the HUD's prompts, refusals and the actionability rule (UX living-vehicle §4, §5.1).</summary>
    public interface IAppendageReadouts
    {
        bool TryGet(VehicleId vehicle, out AppendageReadout readout);
    }

    /// <summary>The reference <see cref="IAppendageReadouts"/>: the parts' deploy states and the mechanisms' refusal rule (one home).</summary>
    public sealed class AppendageReadouts : IAppendageReadouts
    {
        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IVehicleMechanisms _mechanisms;

        public AppendageReadouts(UniverseState universe, IPartCatalog parts, IVehicleMechanisms mechanisms)
        {
            _universe = universe;
            _parts = parts;
            _mechanisms = mechanisms;
        }

        public bool TryGet(VehicleId id, out AppendageReadout readout)
        {
            readout = default;
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle) || vehicle.Situation == Situation.Destroyed)
            {
                return false;
            }

            var wings = new Walk();
            var antenna = new Walk();
            double time = _universe.Time;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                var modules = _parts.Get(part.DefinitionId).Modules;
                for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
                {
                    if (modules[m] is IDeployableModule deployable && deployable.DeployTime > 0 && part.Modules[m] is DeployableModuleState state)
                    {
                        Vehicles.AppendageKind family = AppendageFamilies.Of(deployable);
                        if (family == Vehicles.AppendageKind.Wings)
                        {
                            wings.Add(deployable, state, time, i, vehicle, _mechanisms);
                        }
                        else if (family == Vehicles.AppendageKind.Antenna)
                        {
                            antenna.Add(deployable, state, time, i, vehicle, _mechanisms);
                        }
                    }
                }
            }

            readout = new AppendageReadout(wings.Result(), antenna.Result(), vehicle.ProperAcceleration.Magnitude);
            return true;
        }

        struct Walk
        {
            int _count, _deployed;
            bool _toDeployed;
            double _left, _limit;
            DeployRefusal _refusal;

            public void Add(IDeployableModule module, DeployableModuleState state, double time, int partIndex, VehicleState vehicle, IVehicleMechanisms mechanisms)
            {
                if (_count == 0)
                {
                    _limit = double.PositiveInfinity;
                    _refusal = mechanisms.RefusalFor(vehicle, partIndex, time);
                }

                _count++;
                _deployed += DeployableRule.IsDeployed(module, state, time) ? 1 : 0;
                _toDeployed |= state.Target == DeployTarget.Deployed;
                _left = System.Math.Max(_left, DeployableRule.TimeToRest(module, state, time));
                _limit = System.Math.Min(_limit, module.LoadLimit);
            }

            public AppendageFamily Result() => new AppendageFamily(_count, _deployed, _toDeployed ? DeployTarget.Deployed : DeployTarget.Stowed, _left,
                _count > 0 ? _refusal : DeployRefusal.None, _count > 0 ? _limit : double.PositiveInfinity);
        }
    }
}
