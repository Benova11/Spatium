using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The one home of a surface lift-off's release thrust-to-weight (S5 T9, review C8): what departs when a release fires — every part the
    /// release does not drop — its weight in the local gravity μ/r², and the thrust of the engines on it. The staging rules release on it,
    /// the lift-off phase shows it, and the availability check refuses on it.
    /// </summary>
    public interface IDepartingStage
    {
        /// <summary>The thrust of the engines that stay when activation <paramref name="release"/> fires (−1: none drops), N, in the last step.</summary>
        double Thrust(VehicleId vehicle, int release);

        /// <summary><paramref name="thrust"/> (N) over the weight of what stays when <paramref name="release"/> fires (−1: the whole vehicle), now.</summary>
        double ThrustToWeight(VehicleId vehicle, int release, double thrust);

        /// <summary>Shuts and holds every engine on the parts <paramref name="release"/> drops (A9): the departing stage's throttle does not relight them.</summary>
        void HoldDropped(VehicleState vehicle, int release);

        /// <summary>Lets the engines <see cref="HoldDropped"/> held go again (a lift-off called off).</summary>
        void FreeDropped(VehicleState vehicle, int release);
    }

    /// <summary>The reference <see cref="IDepartingStage"/>, over the stage stack's drop map. One thread (a scratch buffer).</summary>
    public sealed class DepartingStage : IDepartingStage
    {
        readonly UniverseState _universe;
        readonly IStageStack _stack;
        readonly IPartCatalog _parts;
        readonly IBodyCatalog _bodies;
        int[] _drops = new int[64];

        public DepartingStage(UniverseState universe, IStageStack stack, IPartCatalog parts, IBodyCatalog bodies)
        {
            _universe = universe;
            _stack = stack;
            _parts = parts;
            _bodies = bodies;
        }

        public double Thrust(VehicleId id, int release)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return 0;
            }

            Drops(vehicle);
            double thrust = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (release >= 0 && _drops[i] == release)
                {
                    continue;
                }

                foreach (IPartModuleState module in vehicle.Parts[i].Modules)
                {
                    thrust += module is EngineModuleState engine ? engine.CurrentThrust : 0;
                }
            }

            return thrust;
        }

        public double ThrustToWeight(VehicleId id, int release, double thrust)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return 0;
            }

            Drops(vehicle);
            double mass = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (release >= 0 && _drops[i] == release)
                {
                    continue;
                }

                PartState part = vehicle.Parts[i];
                mass += _parts.Get(part.DefinitionId).DryMass;
                foreach (IPartModuleState module in part.Modules)
                {
                    mass += module is TankModuleState tank ? tank.Amount : 0;
                }
            }

            double gravity = _bodies.Get(vehicle.ReferenceBody).GravitationalParameter / vehicle.Position.SqrMagnitude;
            return mass > 0 ? thrust / (mass * gravity) : 0;
        }

        public void HoldDropped(VehicleState vehicle, int release)
        {
            Drops(vehicle);
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                foreach (IPartModuleState module in vehicle.Parts[i].Modules)
                {
                    if (_drops[i] == release && module is EngineModuleState engine)
                    {
                        engine.HeldOff = true;
                        engine.Ignited = false;
                    }
                }
            }
        }

        public void FreeDropped(VehicleState vehicle, int release)
        {
            Drops(vehicle);
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                foreach (IPartModuleState module in vehicle.Parts[i].Modules)
                {
                    if (_drops[i] == release && module is EngineModuleState engine)
                    {
                        engine.HeldOff = false;
                    }
                }
            }
        }

        void Drops(VehicleState vehicle)
        {
            if (_drops.Length < vehicle.Parts.Count)
            {
                _drops = new int[System.Math.Max(vehicle.Parts.Count, 2 * _drops.Length)];
            }

            _stack.DropActivations(vehicle, _drops);
        }
    }
}
