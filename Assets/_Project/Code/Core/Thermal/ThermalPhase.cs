using System;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Thermal
{
    /// <summary>
    /// Aerothermal heating (M5 brief §E; S5 T9: convective and radiative). <b>Place in the step: after Integration, before Coast</b> — it
    /// heats over the step from the end-of-step state (the same air the next step's aerodynamics sees), and a part that fails is broken
    /// off through the separation service when no force of this step is left to share (Structure has already run and Integration has
    /// moved every piece).
    /// <para>For each free vehicle in air that heats (<see cref="IStagnationHeating"/>), with ρ and V the air density and air-relative
    /// speed, the stagnation flux on a nose of radius R is q̇(R) = q̇_conv + q̇_rad: Sutton–Graves k·√(ρ/R)·V³ plus the radiative
    /// correlation's share (<see cref="StagnationHeating"/>).</para>
    /// <list type="bullet">
    /// <item><b>Heat shield</b> — a part with a <see cref="HeatShieldModuleDefinition"/> whose shield end is windward and uncovered
    /// (<see cref="IStackShadowing"/>): q̇(R_n) with R_n from its aero data (<see cref="AeroEnd.ShieldNoseRadius"/>); heat load ∫q̇ dt;
    /// ablator burned dm = f·q̇·A_wet·dt/Q* (f the mean/stagnation factor, A_wet = its factor × πr²) from the part's ablator tank (the
    /// mass and centre of mass follow through the resource path). It fails — <see cref="DestructionCause.HeatShieldBurnThrough"/> at its
    /// minimum ablator, <see cref="DestructionCause.HeatShieldOverload"/> after q̇ has exceeded its material's qualified flux
    /// (<see cref="HeatShieldModuleDefinition.MaxFlux"/>) for longer than its tolerance — and is destroyed (<see cref="IPartLoss"/>): what
    /// it protected is then exposed. The ablator carries the shield part's own heat, so it has no lumped temperature.</item>
    /// <item><b>Every other part</b>: one lumped temperature T, m·c·dT/dt = q̇_in − εσ(T⁴ − T_air⁴)·A_wet, with q̇_in = q̇_f·A_windward
    /// + s·q̇_f·2r·L_side, q̇_f = q̇(F·r) the flux on a flat end face (F = <see cref="ThermalSettings.FaceRadiusFactor"/>, s =
    /// <see cref="ThermalSettings.SideFluxFactor"/>), the areas exposed per <see cref="IStackShadowing"/>, nothing in a windward heat
    /// shield's wake (<see cref="IHeatShieldWake"/>: up to 40° off the flow); m the part's dry mass and its tanks, A_wet its whole
    /// cylinder, c, ε and the limit from <see cref="PartDefinition.Thermal"/>. Past its limit the part is destroyed
    /// (<see cref="DestructionCause.Overheated"/>) — a return stage not jettisoned burns up. A part's temperature starts at the air's
    /// when the phase first meets it; out of the air it is left as it is (no solar or radiative balance in space).</item>
    /// <item><b>The entry record</b> (<see cref="EntryRecord"/>): the stagnation flux (the shield's, else the hottest windward face's),
    /// convective, radiative and total, the loads and peaks, and the peak sensed acceleration while in air and off the ground.</item>
    /// </list>
    /// At most one part fails per vehicle per step (the next step meets the rest). Deterministic; allocation-free except on a loss.
    /// </summary>
    public sealed class ThermalPhase : ISimulationPhase
    {
        readonly IPartCatalog _parts;
        readonly IStackShadowing _shadowing;
        readonly IHeatShieldWake _wake;
        readonly IFlightConditions _conditions;
        readonly IStagnationHeating _heating;
        readonly IPartLoss _loss;
        readonly ThermalSettings _settings;
        bool[] _inWake = new bool[32];

        public ThermalPhase(IPartCatalog parts, IStackShadowing shadowing, IHeatShieldWake wake, IFlightConditions conditions, IStagnationHeating heating,
            IPartLoss loss, ThermalSettings settings)
        {
            _parts = parts;
            _shadowing = shadowing;
            _wake = wake;
            _conditions = conditions;
            _heating = heating;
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
            if (!flight.Air.HasAir || !(flight.AirSpeed > 0) || !_heating.Heats(vehicle.ReferenceBody))
            {
                record.StagnationFlux = 0;
                record.ConvectiveFlux = 0;
                record.RadiativeFlux = 0;
                SettleFaces(vehicle);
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

            int wakeShield = _wake.Compute(vehicle, exposures, air, _inWake);
            bool noseFirst = air.Z >= 0;
            double density = flight.Air.Density, speed = flight.AirSpeed, ambient = flight.Air.Temperature, dt = context.DeltaTime;
            StagnationFlux shieldFlux = default, faceFlux = default;
            int failed = -1;
            bool hasShield = false;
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
                    hasShield = true;
                    StagnationFlux flux = end.ShieldSphereDepth > 0 && windward > 0
                        ? _heating.At(vehicle.ReferenceBody, density, end.ShieldNoseRadius(definition.Radius), speed)
                        : default;
                    if (Ablate(vehicle, part, definition, shield, state, tank, in flux, dt, out DestructionCause shieldCause) && failed < 0)
                    {
                        failed = i;
                        cause = shieldCause;
                    }

                    shieldFlux = flux.Total > shieldFlux.Total ? flux : shieldFlux;
                    continue;
                }

                StagnationFlux reference = _heating.At(vehicle.ReferenceBody, density, _settings.FaceRadiusFactor * definition.Radius, speed);
                faceFlux = windward > 0 && reference.Total > faceFlux.Total ? reference : faceFlux;
                double side = _inWake[i] ? 0 : 2 * definition.Radius * exposures[i].SideLength;
                if (HeatPart(part, definition, reference.Total, windward, side, ambient, dt) && failed < 0)
                {
                    failed = i;
                    cause = DestructionCause.Overheated;
                }
            }

            Record(record, shieldFlux.Total > 0 ? shieldFlux : faceFlux, flight.Altitude, dt);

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
                // Burned up with a heat shield aboard but none facing the flow within its wake angle: the shield was off the airflow (UX gate B8,
                // "entered apex-first"), its angle as the entry read-out measures it.
                double shieldAngle = hasShield && wakeShield < 0 && cause == DestructionCause.Overheated ? System.Math.PI - flight.AngleOfAttack : double.NaN;
                _loss.Destroy(universe, vehicle, vehicle.Parts[failed].InstanceId, cause, context.Time + dt, shieldAngle);
            }
        }

        /// <summary>
        /// One structural part's step: its lumped temperature from the windward face and the exposed side, and — for a part with skin faces —
        /// the windward face's own (or, out of the flow, relaxed to the part's). True when it passes its limit.
        /// </summary>
        bool HeatPart(PartState part, PartDefinition definition, double flux, double windward, double side, double ambient, double dt)
        {
            if (!(part.Temperature > 0))
            {
                part.Temperature = ambient;
            }

            PartThermal thermal = definition.Thermal;
            double heating = flux * (windward + _settings.SideFluxFactor * side);
            double wetted = 2 * System.Math.PI * definition.Radius * (definition.Length + definition.Radius);
            double t2 = part.Temperature * part.Temperature, a2 = ambient * ambient;
            double cooling = thermal.Emissivity * PhysicalConstants.StefanBoltzmann * (t2 * t2 - a2 * a2) * wetted;
            part.Temperature += (heating - cooling) * dt / (PartMass(part, definition) * thermal.HeatCapacity);
            bool faceFailed = false;
            if (thermal.HasFace)
            {
                faceFailed = HeatFace(part, thermal, windward > 0 ? flux : 0.0, ambient, dt);
            }

            return part.Temperature > thermal.MaxTemperature || faceFailed;
        }

        /// <summary>
        /// Out of the air a skin face takes its part's temperature again (conduction over the coast's hours; stated: no transient), so heat from
        /// one exposure is not carried to the next (gate-4 B3).
        /// </summary>
        void SettleFaces(VehicleState vehicle)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                if (part.FaceTemperature > 0 && _parts.Get(part.DefinitionId).Thermal.HasFace)
                {
                    part.FaceTemperature = part.Temperature;
                }
            }
        }

        /// <summary>
        /// A skin face in the flow (<see cref="PartThermal.FaceHeatCapacity"/>): C·dT_f/dt = q̇_f − εσ(T_f⁴ − T_air⁴), from the part's temperature
        /// the first time; true when it passes the part's limit (S5 T8: a capsule that lost its shield, or flown apex first, burns through).
        /// </summary>
        static bool HeatFace(PartState part, PartThermal thermal, double flux, double ambient, double dt)
        {
            if (!(part.FaceTemperature > 0))
            {
                part.FaceTemperature = part.Temperature;
            }

            double t2 = part.FaceTemperature * part.FaceTemperature, a2 = ambient * ambient;
            double cooling = thermal.Emissivity * PhysicalConstants.StefanBoltzmann * (t2 * t2 - a2 * a2);
            part.FaceTemperature += (flux - cooling) * dt / thermal.FaceHeatCapacity;
            return part.FaceTemperature > thermal.MaxTemperature;
        }

        /// <summary>A run over the crew limit open when the air or the flight ends is closed (counted if it lasted past the tolerance).</summary>
        void CloseCrewRun(VehicleState vehicle, double dt)
        {
            if (vehicle.CrewLoad.OverLimitTime > 0)
            {
                CrewLoadRule.Step(vehicle.CrewLoad, 0, CrewLoadRule.LimitOf(vehicle.Parts, _parts), dt);
            }
        }

        /// <summary>The entry record's flux, loads and peaks for this step's stagnation flux.</summary>
        static void Record(EntryRecord record, in StagnationFlux stagnation, double altitude, double dt)
        {
            record.StagnationFlux = stagnation.Total;
            record.ConvectiveFlux = stagnation.Convective;
            record.RadiativeFlux = stagnation.Radiative;
            record.HeatLoad += stagnation.Total * dt;
            record.RadiativeHeatLoad += stagnation.Radiative * dt;
            record.PeakConvectiveFlux = System.Math.Max(record.PeakConvectiveFlux, stagnation.Convective);
            record.PeakRadiativeFlux = System.Math.Max(record.PeakRadiativeFlux, stagnation.Radiative);
            if (stagnation.Total > record.PeakFlux)
            {
                record.PeakFlux = stagnation.Total;
                record.PeakFluxAltitude = altitude;
            }
        }

        /// <summary>
        /// One step of a heat shield at stagnation flux <paramref name="stagnation"/>: its read-outs, the ablator burned, and whether it fails
        /// (true, with the cause).
        /// </summary>
        static bool Ablate(VehicleState vehicle, PartState part, PartDefinition definition, HeatShieldModuleDefinition shield, HeatShieldModuleState state,
            int tank, in StagnationFlux stagnation, double dt, out DestructionCause cause)
        {
            cause = DestructionCause.HeatShieldBurnThrough;
            double flux = stagnation.Total;
            state.StagnationFlux = flux;
            state.RadiativeFlux = stagnation.Radiative;
            state.SurfaceTemperature = shield.SurfaceTemperature(flux);
            state.HeatLoad += flux * dt;
            state.RadiativeHeatLoad += stagnation.Radiative * dt;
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
