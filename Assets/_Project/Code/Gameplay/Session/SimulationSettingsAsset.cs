using System.Collections.Generic;
using Spatium.Core.Contact;
using Spatium.Core.Terrain;
using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using UnityEngine;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// The simulation's tunables as an asset (rules §9): the home of the loop, rails, contact and attitude-controller
    /// numbers and the pad's flat ground. A new asset is seeded from Core's design values (<c>…Settings.Default</c>); the
    /// asset is then the one place to change them. Mapped into Core's plain settings records here, nowhere else. SI units.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Simulation", fileName = "SimulationSettings")]
    public sealed class SimulationSettingsAsset : ScriptableObject
    {
        [Header("Loop")]
        [Tooltip("The fixed integration step, s.")]
        [SerializeField] double _fixedStep = SimulationSettings.Default.FixedStep;
        [Tooltip("The most fixed steps (or rails jumps) one frame may take.")]
        [SerializeField] int _maxStepsPerFrame = SimulationSettings.Default.MaxStepsPerFrame;
        [Tooltip("Warp rates allowed off rails, ascending from 1.")]
        [SerializeField] double[] _physicsWarpRates = ToArray(SimulationSettings.Default.PhysicsWarpRates);
        [Tooltip("Further warp rates allowed only when everything is on rails, ascending.")]
        [SerializeField] double[] _railsWarpRates = ToArray(SimulationSettings.Default.RailsWarpRates);

        [Header("Rails")]
        [Tooltip("A pointing hold must be within this angle of its target before the vehicle goes on rails, rad.")]
        [SerializeField] double _railsAttitudeTolerance = RailsSettings.Default.AttitudeTolerance;
        [Tooltip("…and turning slower than this, rad/s.")]
        [SerializeField] double _railsAngularRateTolerance = RailsSettings.Default.AngularRateTolerance;
        [Tooltip("Above an airless body, the coasting floor sits this far above its highest ground, m.")]
        [SerializeField] double _railsSurfaceMargin = RailsSettings.Default.SurfaceMargin;
        [Tooltip("A vehicle descending within this distance above its floor counts as at the floor, m.")]
        [SerializeField] double _railsBoundaryTolerance = RailsSettings.Default.BoundaryTolerance;

        [Header("Contact")]
        [Tooltip("Hull touchdown on land (and the pad): hard above this sink rate, m/s (M5 brief §G).")]
        [SerializeField] double _landHardSpeed = SurfaceContactTable.Default.For(SurfaceKind.Land).HardSpeed;
        [Tooltip("Hull touchdown on land: destroyed above this impact speed, m/s (M5 brief §G).")]
        [SerializeField] double _destructionSpeed = SurfaceContactTable.Default.For(SurfaceKind.Land).DestructionSpeed;
        [Tooltip("Splashdown: hard above this sink rate, m/s (M5 brief §G: Apollo 9–10.5 m/s under its mains).")]
        [SerializeField] double _waterHardSpeed = SurfaceContactTable.Default.For(SurfaceKind.Water).HardSpeed;
        [Tooltip("Splashdown: destroyed above this sink rate, m/s (M5 brief §G).")]
        [SerializeField] double _waterDestructionSpeed = SurfaceContactTable.Default.For(SurfaceKind.Water).DestructionSpeed;
        [Tooltip("Penalty stiffness of a hull rim point, N/m.")]
        [SerializeField] double _hullStiffness = ContactLaws.Default.HullStiffness;
        [Tooltip("Damping ratio of a hull rim point.")]
        [SerializeField] double _hullDampingRatio = ContactLaws.Default.HullDampingRatio;
        [Tooltip("A leg's bump stop past the end of its stroke, N/m.")]
        [SerializeField] double _bumpStopStiffness = ContactLaws.Default.BumpStopStiffness;
        [Tooltip("Damping ratio of the bump stop.")]
        [SerializeField] double _bumpStopDampingRatio = ContactLaws.Default.BumpStopDampingRatio;
        [Tooltip("Coulomb friction coefficient of every ground contact.")]
        [SerializeField] double _friction = ContactLaws.Default.Friction;
        [Tooltip("Highest contact natural frequency (stiffness cap on each point's apparent mass), rad/s.")]
        [SerializeField] double _maxContactFrequency = ContactLaws.Default.MaxContactFrequency;
        [Tooltip("Natural frequency of a sticking point's tangential spring, rad/s.")]
        [SerializeField] double _stickFrequency = ContactLaws.Default.StickFrequency;
        [Tooltip("Damping ratio of the stick spring.")]
        [SerializeField] double _stickDampingRatio = ContactLaws.Default.StickDampingRatio;
        [Tooltip("Settled: surface speed below this, m/s…")]
        [SerializeField] double _settleSpeed = SettlingRule.Default.Speed;
        [Tooltip("…and rotation relative to the surface below this, rad/s…")]
        [SerializeField] double _settleRate = SettlingRule.Default.Rate;
        [Tooltip("…without a break for this long, s; then the vehicle is held as landed.")]
        [SerializeField] double _settleDwell = SettlingRule.Default.Dwell;
        [Tooltip("Off the ground longer than this, a touchdown is abandoned (a shorter bounce is part of it), s.")]
        [SerializeField] double _bounceWindow = SettlingRule.Default.BounceWindow;
        [Tooltip("The hold's hysteresis: settling needs the net upward specific force without the ground below minus this, lift-off above plus this, m/s².")]
        [SerializeField] double _liftOffMargin = SettlingRule.Default.LiftOffMargin;
        [Tooltip("Contact is looked for when the vehicle is within its own reach plus this of the ground, m.")]
        [SerializeField] double _reachMargin = ContactSettings.Default.ReachMargin;
        [Tooltip("Touchdown limit: sink rate at first contact, m/s.")]
        [SerializeField] double _maxSinkRate = TouchdownLimits.Default.MaxSinkRate;
        [Tooltip("Touchdown limit: sink rate at first contact on a slope, m/s.")]
        [SerializeField] double _maxSinkRateSloped = TouchdownLimits.Default.MaxSinkRateSloped;
        [Tooltip("Touchdown limit: the slope past which the sloped sink rate applies, rad.")]
        [SerializeField] double _slopedAbove = TouchdownLimits.Default.SlopedAbove;
        [Tooltip("Touchdown limit: horizontal speed at first contact, m/s.")]
        [SerializeField] double _maxHorizontalSpeed = TouchdownLimits.Default.MaxHorizontalSpeed;
        [Tooltip("Touchdown limit: ground slope, rad.")]
        [SerializeField] double _maxSlope = TouchdownLimits.Default.MaxSlope;
        [Tooltip("\"Two legs first\": fewer than three pads loaded within this of first contact gets the sloped sink limit, s (producer default 0.1 (U)).")]
        [SerializeField] double _firstPadsWindow = TouchdownLimits.Default.FirstPadsWindow;

        [Header("Attitude controller")]
        [Tooltip("Attitude error at which the proportional demand alone uses the full torque of the weakest axis, rad.")]
        [SerializeField] double _saturationAngle = AttitudeControllerSettings.Default.SaturationAngle;
        [Tooltip("Upper bound on the loop's natural frequency, rad/s.")]
        [SerializeField] double _maxNaturalFrequency = AttitudeControllerSettings.Default.MaxNaturalFrequency;
        [Tooltip("The share of the weaker pitch/yaw angular acceleration the shaped attitude command accelerates at, 0-1 (Core's SlewProfile).")]
        [SerializeField] double _slewAccelerationShare = AttitudeControllerSettings.Default.SlewAccelerationShare;
        [Tooltip("Time constant of the attitude loop's disturbance estimate (air, thrust off the centre of mass), s.")]
        [SerializeField] double _disturbanceTimeConstant = AttitudeControllerSettings.Default.DisturbanceTimeConstant;

        [Header("Terrain")]
        [Tooltip("Radius of the pad's flat ground around each launch site, m.")]
        [SerializeField] double _padRadius = 200.0;
        [Tooltip("A body's newly loaded height field is applied only while every vehicle on it is this far above the ground (old and new), m.")]
        [SerializeField] double _terrainCommitClearance = Spatium.Core.Terrain.HeightFieldCommitPhase.DefaultClearance;

        [Header("Heating")]
        [Tooltip("A flat windward end face heats like a sphere of this many times its radius.")]
        [SerializeField] double _faceRadiusFactor = Spatium.Core.Thermal.ThermalSettings.Default.FaceRadiusFactor;
        [Tooltip("An exposed side's flux as a share of its part's windward-face flux.")]
        [SerializeField] double _sideFluxFactor = Spatium.Core.Thermal.ThermalSettings.Default.SideFluxFactor;
        [Tooltip("The share of the Tauber-Sutton radiative flux flown.")]
        [SerializeField] double _radiativeFactor = Spatium.Core.Thermal.ThermalSettings.Default.RadiativeFactor;
        [Tooltip("Below this air-relative speed the radiative flux is zero, m/s.")]
        [SerializeField] double _radiativeMinSpeed = Spatium.Core.Thermal.ThermalSettings.Default.RadiativeMinSpeed;
        [Tooltip("Above this air-relative speed the radiative correlation is held at its value there, m/s.")]
        [SerializeField] double _radiativeMaxSpeed = Spatium.Core.Thermal.ThermalSettings.Default.RadiativeMaxSpeed;

        [Header("Vehicle systems (M6)")]
        [SerializeField] VehicleSystemsSettingsData _vehicleSystems = new VehicleSystemsSettingsData();

        /// <summary>The vehicle systems' tunables (power, life support, comms, attitude propellant, forecast).</summary>
        public VehicleSystemsSettingsData VehicleSystems => _vehicleSystems ?? new VehicleSystemsSettingsData();

        /// <summary>Radius of the pad's flat ground around each launch site, m.</summary>
        public double PadRadius => _padRadius;

        /// <summary>The height-field commit clearance (<see cref="Spatium.Core.Terrain.HeightFieldCommitPhase"/>), m.</summary>
        public double TerrainCommitClearance => _terrainCommitClearance;

        public SimulationSettings ToSimulationSettings() =>
            new SimulationSettings(_fixedStep, _maxStepsPerFrame, _physicsWarpRates, _railsWarpRates);

        public RailsSettings ToRailsSettings() =>
            new RailsSettings(_railsAttitudeTolerance, _railsAngularRateTolerance, _railsSurfaceMargin, _railsBoundaryTolerance);

        public ContactSettings ToContactSettings() => new ContactSettings(
            new SurfaceContactTable(new[]
            {
                new SurfaceContactLimits(SurfaceKind.Land, _landHardSpeed, _destructionSpeed),
                new SurfaceContactLimits(SurfaceKind.Water, _waterHardSpeed, _waterDestructionSpeed),
                new SurfaceContactLimits(SurfaceKind.Pad, _landHardSpeed, _destructionSpeed),
            }),
            new ContactLaws(_hullStiffness, _hullDampingRatio, _bumpStopStiffness, _bumpStopDampingRatio, _friction, _maxContactFrequency,
                _stickFrequency, _stickDampingRatio),
            new SettlingRule(_settleSpeed, _settleRate, _settleDwell, _bounceWindow, _liftOffMargin),
            new TouchdownLimits(_maxSinkRate, _maxSinkRateSloped, _slopedAbove, _maxHorizontalSpeed, _maxSlope, _firstPadsWindow),
            _reachMargin);

        public AttitudeControllerSettings ToAttitudeControllerSettings() =>
            new AttitudeControllerSettings(_saturationAngle, _maxNaturalFrequency, _slewAccelerationShare, _disturbanceTimeConstant);

        public Spatium.Core.Thermal.ThermalSettings ToThermalSettings() =>
            new Spatium.Core.Thermal.ThermalSettings(_faceRadiusFactor, _sideFluxFactor, _radiativeFactor, _radiativeMinSpeed, _radiativeMaxSpeed);

        static double[] ToArray(IReadOnlyList<double> values)
        {
            var array = new double[values.Count];
            for (int i = 0; i < array.Length; i++)
            {
                array[i] = values[i];
            }

            return array;
        }
    }
}
