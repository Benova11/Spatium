using System.Collections.Generic;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using Spatium.Gameplay.Vehicles;
using UnityEngine;

namespace Spatium.Gameplay.Entry
{
    /// <summary>
    /// The entry plasma on every vehicle drawn (Sprint 5 T7; return UX §9, §11.5), from Core's read-outs only: the stagnation heat flux
    /// and the air (<see cref="IEntryReadouts"/>, <see cref="IFlightConditions"/>) light the shock layer and the wake through the
    /// <see cref="PlasmaModel"/>; the ablator burned per second (the shield's ablator between steps) sheds sparks; each part glows at
    /// its own temperature (the shield at its surface temperature through its art's stagnation mask, any other part at its lumped
    /// temperature — a stage left on burns visibly before it fails; its break is the vehicle's own rebuild). Nothing when the flux is
    /// below the onset. Runs after the vehicles are posed (and floated); keeps the glows for the cockpit and the camera
    /// (<see cref="IEntryGlow"/>). Allocation-free after the first sight of each vehicle and part kind.
    /// </summary>
    public sealed class EntryEffectsPresenter : IFramePresenter, IEntryGlow
    {
        sealed class Ablation
        {
            public double Time = double.NaN;
            public double Ablator;
            public float Rate;
        }

        readonly IUniverseReader _universe;
        readonly IVehicleViewReader _views;
        readonly IEntryReadouts _readouts;
        readonly IFlightConditions _conditions;
        readonly IPartCatalog _parts;
        readonly EntryLook _look;
        readonly ISimulationCoordinator _coordinator;
        readonly Dictionary<string, bool> _isShield = new Dictionary<string, bool>();
        readonly Dictionary<string, float> _radius = new Dictionary<string, float>();
        readonly Dictionary<int, EntryGlow> _glows = new Dictionary<int, EntryGlow>();
        readonly Dictionary<int, Ablation> _ablation = new Dictionary<int, Ablation>();
        readonly Color _sparkColour;

        public EntryEffectsPresenter(IUniverseReader universe, IVehicleViewReader views, IEntryReadouts readouts, IFlightConditions conditions,
            IPartCatalog parts, EntryLook look, ISimulationCoordinator coordinator)
        {
            _universe = universe;
            _views = views;
            _readouts = readouts;
            _conditions = conditions;
            _parts = parts;
            _look = look;
            _coordinator = coordinator;
            // A char fleck near 2,500 K: the blackbody's colour, normalised (its luminance is the settings').
            Color fleck = look.Incandescence.Radiance(2500f, 1f);
            float peak = Mathf.Max(fleck.r, Mathf.Max(fleck.g, fleck.b));
            _sparkColour = peak > 0f ? new Color(fleck.r / peak, fleck.g / peak, fleck.b / peak, 1f) : Color.white;
        }

        public float BrightestShock { get; private set; }

        public bool TryGet(VehicleId vehicle, out EntryGlow glow) => _glows.TryGetValue(vehicle.Value, out glow) && glow.Glowing;

        public void Present(float frameSeconds)
        {
            BrightestShock = 0f;
            _glows.Clear();
            EntryEffectsSettings settings = _look.Settings;
            double time = _coordinator.RenderTime;
            IReadOnlyList<IVehicleReader> vehicles = _universe.Vehicles;
            for (int i = 0; i < vehicles.Count; i++)
            {
                IVehicleReader vehicle = vehicles[i];
                if (!_views.TryGetVehicle(vehicle.Id.Value, out VehicleView view))
                {
                    continue;
                }

                bool flying = vehicle.Situation == Situation.Flying;
                EntryReadout readout = default;
                bool hasReadout = flying && _readouts.TryGet(vehicle.Id, out readout);
                FlightConditions flight = flying
                    ? _conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude)
                    : default;
                EntryGlow glow = hasReadout && flight.Air.HasAir ? _look.Plasma.Glow(readout.StagnationFlux, flight.Air.Density) : default;
                GlowParts(view, vehicle, hasReadout ? readout.ShieldSurfaceTemperature : 0.0);
                float rate = AblationRate(vehicle.Id.Value, time, hasReadout ? readout.Ablator : double.NaN);

                if (!glow.Glowing || !(flight.AirSpeed > 0))
                {
                    view.Entry.SetVisible(false);
                    continue;
                }

                _glows[vehicle.Id.Value] = glow;
                BrightestShock = Mathf.Max(BrightestShock, glow.ShockLuminance);
                Pose(view, vehicle, flight, out float radius);
                float dense = _look.Plasma.Dense(flight.Air.Density);
                view.Entry.SetVisible(true);
                view.Entry.SetShock(glow.ShockLuminance, glow.ShockColour, settings.ShockCoreWhite, dense);
                view.Entry.SetWake(glow.WakeLuminance, glow.WakeColour, _look.Plasma.WakeLength(flight.AirSpeed, flight.Air.Density, radius), dense);
                view.Entry.SetSparks(Mathf.Min(settings.MaxSparkRate, rate * settings.SparksPerKilogram), settings.SparkSpeed, _sparkColour,
                    settings.SparkLuminance);
                view.Entry.SetLight(glow.ShockColour, glow.ShockLuminance * settings.LightLumensPerNit);
            }
        }

        /// <summary>The plasma's frame: its origin at the stagnation point (the vehicle's most windward part face), +Y downstream.</summary>
        void Pose(VehicleView view, IVehicleReader vehicle, in FlightConditions flight, out float radius)
        {
            Vector3 downstream = -SceneSpace.ToScene(flight.AirVelocity).normalized;
            Transform pose = view.transform;
            Vector3 centre = pose.TransformPoint(SceneSpace.ToScene(vehicle.CentreOfMass));
            float front = 0f;
            radius = 0.5f;
            IReadOnlyList<IPartReader> parts = vehicle.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                float r = Radius(parts[i].DefinitionId);
                radius = Mathf.Max(radius, r);
                Vector3 at = pose.TransformPoint(SceneSpace.ToScene(parts[i].Position));
                front = Mathf.Max(front, Vector3.Dot(at - centre, -downstream) + 0.5f * r);
            }

            view.Entry.SetPose(centre - downstream * front, downstream, radius);
        }

        void GlowParts(VehicleView view, IVehicleReader vehicle, double shieldTemperature)
        {
            EntryEffectsSettings settings = _look.Settings;
            IReadOnlyList<IPartReader> parts = vehicle.Parts;
            for (int i = 0; i < parts.Count && i < view.Parts.Count; i++)
            {
                IPartReader part = parts[i];
                float kelvin = (float)(IsShield(part.DefinitionId) ? shieldTemperature : part.Temperature);
                Color radiance = kelvin > settings.GlowOnset ? _look.Incandescence.Radiance(kelvin, settings.Emissivity) : Color.black;
                view.Parts[i].SetGlow(radiance);
            }
        }

        /// <summary>The shield's ablator burned per second of simulation time, kg/s, smoothed (0 without a shield or a step).</summary>
        float AblationRate(int id, double time, double ablator)
        {
            if (!_ablation.TryGetValue(id, out Ablation state))
            {
                state = new Ablation();
                _ablation[id] = state;
            }

            if (double.IsNaN(ablator))
            {
                state.Time = double.NaN;
                state.Rate = 0f;
                return 0f;
            }

            if (!double.IsNaN(state.Time) && time > state.Time + 1e-6)
            {
                float measured = (float)System.Math.Max(0.0, (state.Ablator - ablator) / (time - state.Time));
                float blend = 1f - Mathf.Exp(-(float)(time - state.Time) / Mathf.Max(1e-3f, _look.Settings.AblationSmoothing));
                state.Rate = Mathf.Lerp(state.Rate, measured, blend);
            }

            if (double.IsNaN(state.Time) || time > state.Time + 1e-6)
            {
                state.Time = time;
                state.Ablator = ablator;
            }

            return state.Rate;
        }

        bool IsShield(string definitionId)
        {
            if (!_isShield.TryGetValue(definitionId, out bool shield))
            {
                PartDefinition definition = _parts.Get(definitionId);
                for (int m = 0; m < definition.Modules.Count && !shield; m++)
                {
                    shield = definition.Modules[m] is HeatShieldModuleDefinition;
                }

                _isShield[definitionId] = shield;
            }

            return shield;
        }

        float Radius(string definitionId)
        {
            if (!_radius.TryGetValue(definitionId, out float radius))
            {
                radius = (float)_parts.Get(definitionId).Radius;
                _radius[definitionId] = radius;
            }

            return radius;
        }
    }
}
