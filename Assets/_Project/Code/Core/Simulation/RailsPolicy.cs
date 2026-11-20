using Spatium.Core.Bodies;
using Spatium.Core.Gravity;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The reference <see cref="IRailsPolicy"/>. Everything is on rails when <see cref="IRailsHandoff.Assess"/> clears every
    /// vehicle. A jump is split at the earliest of: a coasting vehicle's next reference change
    /// (<see cref="IGravityModel.TryFindReferenceChange"/>), its entry below its coasting floor (time to the floor radius by
    /// <see cref="IOrbitMath.TryGetTimeToRadius"/>), and the next scheduled event. A jump moves held vehicles with the hold
    /// and coasting vehicles analytically, then lets the handoff take off rails any vehicle that reached its floor — so a
    /// falling vehicle is integrated from the top of the atmosphere (or the terrain floor) and the contact phase lands or
    /// destroys it; nothing tunnels through a planet at warp.
    /// </summary>
    public sealed class RailsPolicy : IRailsPolicy
    {
        readonly IRailsHandoff _handoff;
        readonly IReferenceFrameHandoff _frames;
        readonly IGravityModel _gravity;
        readonly IOrbitMath _orbitMath;
        readonly IBodyCatalog _catalog;
        readonly IVehicleHold _hold;
        readonly IWarpEventSchedule _schedule;

        public RailsPolicy(
            IRailsHandoff handoff,
            IReferenceFrameHandoff frames,
            IGravityModel gravity,
            IOrbitMath orbitMath,
            IBodyCatalog catalog,
            IVehicleHold hold,
            IWarpEventSchedule schedule)
        {
            _handoff = handoff;
            _frames = frames;
            _gravity = gravity;
            _orbitMath = orbitMath;
            _catalog = catalog;
            _hold = hold;
            _schedule = schedule;
        }

        public bool AllOnRails(UniverseState universe)
        {
            for (int i = 0; i < universe.Vehicles.Count; i++)
            {
                if (_handoff.Assess(universe.Vehicles[i]) != WarpLimitReason.None)
                {
                    return false;
                }
            }

            return true;
        }

        public RailsJump NextJump(UniverseState universe, double remaining)
        {
            double time = universe.Time;
            double best = remaining;
            bool drops = false;
            for (int i = 0; i < universe.Vehicles.Count; i++)
            {
                VehicleState vehicle = universe.Vehicles[i];
                if (vehicle.Situation != Situation.Coasting && vehicle.Situation != Situation.Flying)
                {
                    continue;
                }

                bool active = vehicle.Id == universe.ActiveVehicleId;
                if (_gravity.TryFindReferenceChange(vehicle.ReferenceBody, vehicle.State, time, best, out ReferenceChange change) &&
                    Shortens(change.Time - time, ref best))
                {
                    drops = active;
                }

                double mu = _catalog.Get(vehicle.ReferenceBody).GravitationalParameter;
                double floor = _handoff.FloorRadius(vehicle.ReferenceBody);
                if (_orbitMath.TryGetTimeToRadius(vehicle.State, mu, floor, RadialDirection.Inward, out double toFloor) &&
                    Shortens(toFloor, ref best))
                {
                    drops = active;
                }
            }

            if (_schedule.TryGetNextEvent(time, out double scheduled) && (Shortens(scheduled - time, ref best) || scheduled - time == best))
            {
                drops = true;
            }

            return new RailsJump(best, drops);
        }

        public void Jump(UniverseState universe, in StepContext context)
        {
            _handoff.Update(universe, context.Time);
            for (int i = 0; i < universe.Vehicles.Count; i++)
            {
                VehicleState vehicle = universe.Vehicles[i];
                if (vehicle.Situation == Situation.Destroyed)
                {
                    continue;
                }

                if (_hold.IsHeld(vehicle))
                {
                    vehicle.PreviousReferencePosition = vehicle.ReferencePosition;
                    vehicle.PreviousAttitude = vehicle.Attitude;
                    _hold.Hold(vehicle, in context);
                }
                else if (vehicle.Situation == Situation.Coasting)
                {
                    vehicle.PreviousReferencePosition = vehicle.ReferencePosition;
                    vehicle.PreviousAttitude = vehicle.Attitude;
                    _frames.Coast(vehicle, context.Time, context.DeltaTime);
                }
            }

            _handoff.Update(universe, context.Time + context.DeltaTime);
        }

        /// <summary>
        /// Takes a boundary <paramref name="dt"/> from now as the jump's end if it comes first. Only boundaries ahead of now
        /// count: one at now is crossed by the coast itself.
        /// </summary>
        static bool Shortens(double dt, ref double best)
        {
            if (dt > 0 && dt < best)
            {
                best = dt;
                return true;
            }

            return false;
        }
    }
}
