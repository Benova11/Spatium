using System;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Thermal
{
    /// <summary>
    /// Aerothermal heating (M5 brief §E; design §8: convective only, radiative heating not modelled). <b>Place in the step: after
    /// Integration, before Coast</b> — it heats over the step from the end-of-step state (the same air the next step's aerodynamics
    /// sees), and a part that fails is broken off through the separation service when no force of this step is left to share
    /// (Structure has already run and Integration has moved every piece).
    /// <para>For each free vehicle in air whose body's atmosphere has a Sutton–Graves constant k (<see cref="SuttonGraves"/>), with ρ
    /// and V the air density and air-relative speed:</para>
    /// <list type="bullet">
    /// <item><b>Heat shield</b> — a part with a <see cref="HeatShieldModuleDefinition"/> whose shield end is windward and uncovered
    /// (<see cref="IStackShadowing"/>): stagnation flux q̇ = k·√(ρ/R_n)·V³ with R_n from its aero data (<see cref="AeroEnd.ShieldNoseRadius"/>);
    /// heat load ∫q̇ dt; ablator burned dm = f·q̇·A_wet·dt/Q* (f the mean/stagnation factor, A_wet = its factor × πr²) from the part's
    /// ablator tank (the mass and centre of mass follow through the resource path). It fails — <see cref="DestructionCause.HeatShieldBurnThrough"/>
    /// at its minimum ablator, <see cref="DestructionCause.HeatShieldOverload"/> after q̇ has exceeded εσT_max⁴ for longer than its
    /// tolerance — and is destroyed (<see cref="IPartLoss"/>): what it protected is then exposed. The ablator carries the shield part's
    /// own heat, so it has no lumped temperature.</item>
    /// <item><b>Every other part</b>: one lumped temperature T, m·c·dT/dt = q̇_in − εσ(T⁴ − T_air⁴)·A_wet, with q̇_in = q̇_f·A_windward
    /// + s·q̇_f·2r·L_side, q̇_f = k·√(ρ/(F·r))·V³ the flux on a flat end face (F = <see cref="ThermalSettings.FaceRadiusFactor"/>, s =
    /// <see cref="ThermalSettings.SideFluxFactor"/>), the areas exposed per <see cref="IStackShadowing"/>, nothing in a windward heat
    /// shield's wake (<see cref="IHeatShieldWake"/>: up to 40° off the flow); m the part's dry mass and its tanks, A_wet its whole
    /// cylinder, c, ε and the limit from <see cref="PartDefinition.Thermal"/>. Past its limit the part is destroyed
    /// (<see cref="DestructionCause.Overheated"/>) — a return stage not jettisoned burns up. A part's temperature starts at the air's
    /// when the phase first meets it; out of the air it is left as it is (no solar or radiative balance in space).</item>
    /// <item><b>The entry record</b> (<see cref="EntryRecord"/>): the stagnation flux (the shield's, else the hottest windward face's),
    /// its load and peak, and the peak sensed acceleration while in air and off the ground.</item>
    /// </list>
    /// At most one part fails per vehicle per step (the next step meets the rest). Deterministic; allocation-free except on a loss.
    /// </summary>
    public sealed class ThermalPhase : ISimulationPhase
    {
        readonly IPartCatalog _parts;
        readonly IStackShadowing _shadowing;
        readonly IHeatShieldWake _wake;
        readonly IFlightConditions _conditions;
        readonly IBodyCatalog _bodies;
        readonly IPartLoss _loss;
        readonly ThermalSettings _settings;
        bool[] _inWake = new bool[32];

        public ThermalPhase(IPartCatalog parts, IStackShadowing shadowing, IHeatShieldWake wake, IFlightConditions conditions, IBodyCatalog bodies,
            IPartLoss loss, ThermalSettings settings)
        {
            _parts = parts;
            _shadowing = shadowing;
            _wake = wake;
            _conditions = conditions;
            _bodies = bodies;
            _loss = loss;
            _settings = settings;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            // A loss appends pieces: they are heated from the next step.
            int count = universe.Vehicles.Count;
            for (int v = 0; v < count; v++)
            {
                VehicleState vehicle = universe.Vehicles[v];
                if (vehicle.Situation == Situation.Flying)
                {
                    StepVehicle(universe, vehicle, in context);
                }
                else
                {
                    CloseCrewRun(vehicle, context.DeltaTime);
                }
            }
        }

        void StepVehicle(UniverseState universe, VehicleState vehicle, in StepContext context)
        {
            EntryRecord record = vehicle.Entry;
            FlightConditions flight = _conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude);
            double k = _bodies.Get(vehicle.ReferenceBody).Atmosphere.StagnationHeatingConstant;
            if (!flight.Air.HasAir || !(flight.AirSpeed > 0) || !(k > 0))
            {
                record.StagnationFlux = 0;
                CloseCrewRun(vehicle, context.DeltaTime);
                return;
            }

            int n = vehicle.Parts.Count;
            PartExposure[] exposures = _shadowing.Exposure(vehicle);
            Vector3d air = vehicle.Attitude.Inverse.Rotate(flight.AirVelocity);
            if (_inWake.Length < n)
            {
                _inWake = new bool[System.Math.Max(n, _inWake.Length * 2)];
            }

            _wake.Compute(vehicle, exposures, air, _inWake);
            bool noseFirst = air.Z >= 0;
            double density = flight.Air.Density, speed = flight.AirSpeed, ambient = flight.Air.Temperature, dt = context.DeltaTime;
            double shieldFlux = 0, faceFlux = 0;
            int failed = -1;
            DestructionCause cause = DestructionCause.Overheated;
            for (int i = 0; i < n; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                if (definition.Aero.IsStowed)
                {
                    continue;
                }

                bool facesUp = part.Rotation.Rotate(Vector3d.UnitZ).Z >= 0;
                AeroEnd end = noseFirst == facesUp ? definition.Aero.Top : definition.Aero.Bottom;
                double windward = _inWake[i] ? 0 : noseFirst ? exposures[i].UpperArea : exposures[i].LowerArea;
                if (TryShield(part, definition, out HeatShieldModuleDefinition shield, out HeatShieldModuleState state, out int tank))
                {
                    double flux = end.ShieldSphereDepth > 0 && windward > 0
                        ? SuttonGraves.StagnationFlux(k, density, end.ShieldNoseRadius(definition.Radius), speed)
                        : 0;
                    if (Ablate(vehicle, part, definition, shield, state, tank, flux, dt, out DestructionCause shieldCause) && failed < 0)
                    {
                        failed = i;
                        cause = shieldCause;
                    }

                    shieldFlux = System.Math.Max(shieldFlux, flux);
                    continue;
                }

                if (!(part.Temperature > 0))
                {
                    part.Temperature = ambient;
                }

                double reference = SuttonGraves.StagnationFlux(k, density, _settings.FaceRadiusFactor * definition.Radius, speed);
                double side = _inWake[i] ? 0 : 2 * definition.Radius * exposures[i].SideLength;
                double heating = reference * (windward + _settings.SideFluxFactor * side);
                faceFlux = windward > 0 ? System.Math.Max(faceFlux, reference) : faceFlux;
                PartThermal thermal = definition.Thermal;
                double wetted = 2 * System.Math.PI * definition.Radius * (definition.Length + definition.Radius);
                double t2 = part.Temperature * part.Temperature, a2 = ambient * ambient;
                double cooling = thermal.Emissivity * PhysicalConstants.StefanBoltzmann * (t2 * t2 - a2 * a2) * wetted;
                part.Temperature += (heating - cooling) * dt / (PartMass(part, definition) * thermal.HeatCapacity);
                if (part.Temperature > thermal.MaxTemperature && failed < 0)
                {
                    failed = i;
                    cause = DestructionCause.Overheated;
                }
            }

            double stagnation = shieldFlux > 0 ? shieldFlux : faceFlux;
            record.StagnationFlux = stagnation;
            record.HeatLoad += stagnation * dt;
            if (stagnation > record.PeakFlux)
            {
                record.PeakFlux = stagnation;
                record.PeakFluxAltitude = flight.Altitude;
            }

            // The flight's peak g: the air's and the chutes', not a touchdown's (the contact report has its own).
            double sensed = vehicle.Touchdown.Touching ? 0 : vehicle.ProperAcceleration.Magnitude;
            if (sensed > record.PeakAcceleration)
            {
                record.PeakAcceleration = sensed;
                record.PeakAccelerationAltitude = flight.Altitude;
                record.PeakAccelerationTime = context.Time + dt;
            }

            // The crew's limit (UX return-and-entry §12): the same sensed acceleration, against its command module's data.
            CrewLoadRule.Step(vehicle.CrewLoad, sensed, CrewLoadRule.LimitOf(vehicle.Parts, _parts), dt);

            if (failed >= 0)
            {
                _loss.Destroy(universe, vehicle, vehicle.Parts[failed].InstanceId, cause, context.Time + dt);
            }
        }

        /// <summary>A run over the crew limit open when the air or the flight ends is closed (counted if it lasted past the tolerance).</summary>
        void CloseCrewRun(VehicleState vehicle, double dt)
        {
            if (vehicle.CrewLoad.OverLimitTime > 0)
            {
                CrewLoadRule.Step(vehicle.CrewLoad, 0, CrewLoadRule.LimitOf(vehicle.Parts, _parts), dt);
            }
        }

        /// <summary>
        /// One step of a heat shield at stagnation flux <paramref name="flux"/>: its read-outs, the ablator burned, and whether it fails
        /// (true, with the cause).
        /// </summary>
        static bool Ablate(VehicleState vehicle, PartState part, PartDefinition definition, HeatShieldModuleDefinition shield, HeatShieldModuleState state,
            int tank, double flux, double dt, out DestructionCause cause)
        {
            cause = DestructionCause.HeatShieldBurnThrough;
            state.StagnationFlux = flux;
            state.SurfaceTemperature = shield.SurfaceTemperature(flux);
            state.HeatLoad += flux * dt;
            state.PeakFlux = System.Math.Max(state.PeakFlux, flux);
            state.OverLimitTime = flux > shield.MaxFlux ? state.OverLimitTime + dt : 0;
            if (!(flux > 0))
            {
                return false;
            }

            double wetted = shield.WettedAreaFactor * System.Math.PI * definition.Radius * definition.Radius;
            double burned = shield.MeanToStagnation * flux * wetted * dt / shield.AblationHeat;
            // A shield without an ablator tank (data that names none) only fails by overload.
            if (tank >= 0 && part.Modules[tank] is TankModuleState ablator)
            {
                double taken = System.Math.Min(burned, ablator.Amount);
                ablator.Amount -= taken;
                state.AblatorUsed += taken;
                vehicle.InvalidateMass();
                if (ablator.Amount <= shield.MinimumAblator)
                {
                    return true;
                }
            }

            cause = DestructionCause.HeatShieldOverload;
            return state.OverLimitTime > shield.OverLimitTolerance;
        }

        /// <summary>The part's heat-shield module and state, and the index of its ablator tank (−1 for none).</summary>
        static bool TryShield(PartState part, PartDefinition definition, out HeatShieldModuleDefinition shield, out HeatShieldModuleState state, out int tank)
        {
            shield = null;
            state = null;
            tank = -1;
            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is HeatShieldModuleDefinition s && part.Modules[m] is HeatShieldModuleState st)
                {
                    shield = s;
                    state = st;
                }
            }

            if (shield == null)
            {
                return false;
            }

            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is TankModuleDefinition t && t.Resource == shield.Ablator)
                {
                    tank = m;
                }
            }

            return true;
        }

        /// <summary>The part's mass: dry plus whatever its tanks hold, kg.</summary>
        static double PartMass(PartState part, PartDefinition definition)
        {
            double mass = definition.DryMass;
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is TankModuleState tank)
                {
                    mass += tank.Amount;
                }
            }

            return mass;
        }
    }
}
