using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// A settled attitude hold's propellant as a closed form (M6 brief §5, Finding 5): a coasting vehicle (on rails at any warp, or at 1×:
    /// its controller commands nothing there) with a hold mode burns the limit cycle of <see cref="LimitCycle.MassRate"/> per axis at the
    /// dead-band in force — the pilot's, or AUTO: the coasting value, the pointing value while a flight program is engaged — shared over
    /// the sources that can fire in proportion to their authority on that axis, each from its host. A segment ends where a host crosses a
    /// warning fraction or empties (its thrusters go inert, the share moves). Active control (slews, ORIENT, entry) is burnt by the
    /// actuators from the torque they deliver. Reads only: the dead-band is latched onto the vehicle's commands (saved) by
    /// <see cref="DeadBandLatchRule"/>, never by a forecast (S6 gate-4 N1).
    /// </summary>
    public sealed class AttitudeHoldRule : IVehicleSystemRule
    {
        readonly IPartCatalog _parts;
        readonly IMassProperties _mass;
        readonly IThrusterSupply _supply;
        readonly IControlInputBuffer _inputs;
        readonly AttitudePropellantSettings _settings;
        readonly List<HoldDraw> _draws = new List<HoldDraw>();

        public AttitudeHoldRule(IPartCatalog parts, IMassProperties mass, IThrusterSupply supply, IControlInputBuffer inputs, AttitudePropellantSettings settings)
        {
            _parts = parts;
            _mass = mass;
            _supply = supply;
            _inputs = inputs;
            _settings = settings;
        }

        public bool ForecastsStops => true;

        /// <summary>The dead-band in force on <paramref name="vehicle"/>, rad (pure: the pilot's from the input, else as latched on its commands).</summary>
        public double DeadBand(VehicleState vehicle)
        {
            double pilot = PilotDeadBand(vehicle);
            return pilot > 0 ? pilot : vehicle.Program.Engaged ? _settings.PointingDeadBand : _settings.CoastingDeadBand;
        }

        /// <summary>The pilot's dead-band, rad; 0 for AUTO. Read through the input (what <see cref="DeadBandLatchRule"/> latches onto the commands).</summary>
        public double PilotDeadBand(VehicleState vehicle) => _inputs.TryRead(vehicle.Id, out ControlInput input) ? input.DeadBand : vehicle.Commands.DeadBand;

        /// <summary>The hold's propellant draws now, per host (empty when not holding on rails), kg/s.</summary>
        public IReadOnlyList<HoldDraw> Draws(VehicleState vehicle)
        {
            Collect(vehicle);
            return _draws;
        }

        public double NextBreak(in SystemSegment segment, double horizon)
        {
            VehicleState vehicle = segment.Vehicle;
            Collect(vehicle);
            double next = double.PositiveInfinity;
            for (int k = 0; k < _draws.Count; k++)
            {
                HoldDraw d = _draws[k];
                double available = _supply.Available(vehicle, d.Host, d.Propulsion), capacity = _supply.Capacity(vehicle, d.Host, d.Propulsion);
                next = System.Math.Min(next, Until(available, 0, d.Rate));
                next = System.Math.Min(next, Until(available, _settings.Caution * capacity, d.Rate));
                next = System.Math.Min(next, Until(available, _settings.Warning * capacity, d.Rate));
            }

            return next;
        }

        public void Advance(in SystemSegment segment, double dt, ISystemEventLog log)
        {
            VehicleState vehicle = segment.Vehicle;
            Collect(vehicle);
            for (int k = 0; k < _draws.Count; k++)
            {
                HoldDraw d = _draws[k];
                _supply.Draw(vehicle, d.Host, d.Propulsion, d.Rate * dt, segment.Time + dt, log);
            }
        }

        static double Until(double amount, double level, double rate)
        {
            double t = (amount - level) / rate;
            return rate > 0 && t > 1e-9 ? t : double.PositiveInfinity;
        }

        void Collect(VehicleState vehicle)
        {
            _draws.Clear();
            if (vehicle.Situation != Situation.Coasting || vehicle.Commands.AttitudeMode == AttitudeMode.Free)
            {
                return;
            }

            MassProperties mass = _mass.Get(vehicle);
            Vector3d com = mass.CentreOfMass;
            Vector3d total = Vector3d.Zero;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < vehicle.Parts.Count; i++)
                {
                    PartState part = vehicle.Parts[i];
                    var modules = _parts.Get(part.DefinitionId).Modules;
                    for (int m = 0; m < modules.Count; m++)
                    {
                        if (!(modules[m] is IControlTorqueModule source) || !_supply.CanFire(vehicle, i, source))
                        {
                            continue;
                        }

                        Vector3d limits = source.TorqueAbout(part.Position, part.Rotation, com);
                        if (pass == 0)
                        {
                            total += limits;
                        }
                        else if (source is AttitudeThrusterModuleDefinition thrusters && !thrusters.Propulsion.IsFree)
                        {
                            double rate = Rate(thrusters, limits, thrusters.ThrustAbout(part.Position, part.Rotation, com), total, in mass, DeadBand(vehicle));
                            Add(_supply.HostOf(vehicle, i, thrusters.Propulsion), thrusters.Propulsion, rate);
                        }
                    }
                }
            }
        }

        double Rate(AttitudeThrusterModuleDefinition t, Vector3d limits, Vector3d thrust, Vector3d total, in MassProperties mass, double deadBand)
        {
            RcsPropulsion p = t.Propulsion;
            return Axis(t, limits.X, thrust.X, total.X, mass.Inertia.M00, deadBand, p) + Axis(t, limits.Y, thrust.Y, total.Y, mass.Inertia.M11, deadBand, p)
                   + Axis(t, limits.Z, thrust.Z, total.Z, mass.Inertia.M22, deadBand, p);
        }

        double Axis(AttitudeThrusterModuleDefinition t, double limit, double thrust, double total, double inertia, double deadBand, RcsPropulsion p)
        {
            if (!(limit > 0) || !(thrust > 0) || !(total > 0))
            {
                return 0;
            }

            // The mean arm of the nozzles reaching this axis: τ_max = Nᵢ·F·ℓ.
            double arm = limit / thrust;
            return limit / total * LimitCycle.MassRate(_settings.PulseNozzles, t.Thrust, p.MinimumPulse, arm, inertia, deadBand, p.PulsedIsp);
        }

        void Add(int host, RcsPropulsion propulsion, double rate)
        {
            if (host < 0 || !(rate > 0))
            {
                return;
            }

            for (int k = 0; k < _draws.Count; k++)
            {
                if (_draws[k].Host == host && ReferenceEquals(_draws[k].Propulsion, propulsion))
                {
                    _draws[k] = new HoldDraw(host, propulsion, _draws[k].Rate + rate);
                    return;
                }
            }

            _draws.Add(new HoldDraw(host, propulsion, rate));
        }
    }

    /// <summary>One host's propellant rate in a settled hold.</summary>
    public readonly struct HoldDraw
    {
        public HoldDraw(int host, RcsPropulsion propulsion, double rate)
        {
            Host = host;
            Propulsion = propulsion;
            Rate = rate;
        }

        /// <summary>The host's part index.</summary>
        public int Host { get; }

        public RcsPropulsion Propulsion { get; }

        /// <summary>kg/s.</summary>
        public double Rate { get; }
    }
}
