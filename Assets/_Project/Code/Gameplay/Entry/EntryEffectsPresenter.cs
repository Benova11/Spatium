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
        readonly IVehicleViewLookup _views;
        readonly IEntryReadouts _readouts;
        readonly IFlightConditions _conditions;
        readonly IPartCatalog _parts;
        readonly EntryLook _look;
        readonly Spatium.Gameplay.Cockpit.ICockpitInterior _cabin;
        readonly Dictionary<string, bool> _isShield = new Dictionary<string, bool>();
        readonly Dictionary<string, float> _radius = new Dictionary<string, float>();
        readonly Dictionary<string, float> _length = new Dictionary<string, float>();
        readonly Dictionary<int, EntryGlow> _glows = new Dictionary<int, EntryGlow>();
        readonly Dictionary<int, Ablation> _ablation = new Dictionary<int, Ablation>();
        readonly HashSet<int> _drawn = new HashSet<int>();
        readonly List<int> _gone = new List<int>();
        readonly Color _sparkColour;

        public EntryEffectsPresenter(IUniverseReader universe, IVehicleViewLookup views, IEntryReadouts readouts, IFlightConditions conditions,
            IPartCatalog parts, EntryLook look, Spatium.Gameplay.Cockpit.ICockpitInterior cabin)
        {
            _universe = universe;
            _views = views;
            _readouts = readouts;
            _conditions = conditions;
            _parts = parts;
            _look = look;
            _cabin = cabin;
            // A char fleck: the blackbody's colour at its temperature, normalised (its luminance is the settings').
            Color fleck = look.Incandescence.Radiance(look.Settings.SparkTemperature, 1f);
            float peak = Mathf.Max(fleck.r, Mathf.Max(fleck.g, fleck.b));
            _sparkColour = peak > 0f ? new Color(fleck.r / peak, fleck.g / peak, fleck.b / peak, 1f) : Color.white;
        }

        public float BrightestShock { get; private set; }

        float _brightestShield;

        public bool TryGet(VehicleId vehicle, out EntryGlow glow) => _glows.TryGetValue(vehicle.Value, out glow) && glow.Glowing;

        public void Present(float frameSeconds)
        {
            BrightestShock = 0f;
            _brightestShield = 0f;
            _glows.Clear();
            _drawn.Clear();
            EntryEffectsSettings settings = _look.Settings;
            double time = _universe.Time;
            IReadOnlyList<IVehicleReader> vehicles = _universe.Vehicles;
            for (int i = 0; i < vehicles.Count; i++)
            {
                IVehicleReader vehicle = vehicles[i];
                if (!_views.TryGetVehicle(vehicle.Id.Value, out VehicleView view))
                {
                    continue;
                }

                _drawn.Add(vehicle.Id.Value);
                bool flying = vehicle.Situation == Situation.Flying;
                EntryReadout readout = default;
                bool hasReadout = flying && _readouts.TryGet(vehicle.Id, out readout);
                FlightConditions flight = flying
                    ? _conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude)
                    : default;
                EntryGlow glow = hasReadout && flight.Air.HasAir ? _look.Plasma.Glow(readout.ConvectiveFlux, readout.RadiativeFlux, flight.Air.Density) : default;
                _brightestShield = 0f;
                GlowParts(view, vehicle, hasReadout ? readout.ShieldSurfaceTemperature : 0.0);
                float rate = AblationRate(vehicle.Id.Value, time, hasReadout ? readout.Ablator : double.NaN);

                if (!glow.Glowing || !(flight.AirSpeed > 0))
                {
                    view.Entry.SetVisible(false);
                    continue;
                }

                _glows[vehicle.Id.Value] = glow;
                // The camera meters on the brightest thing the plasma shows: the shock layer, or the shield's core through it.
                BrightestShock = Mathf.Max(BrightestShock, Mathf.Max(glow.ShockLuminance, _brightestShield));
                Pose(view, vehicle, flight, out float radius);
                float dense = _look.Plasma.Dense(flight.Air.Density);
                view.Entry.SetVisible(true);
                view.Entry.SetShock(glow.ShockLuminance, glow.ShockColour, settings.ShockCoreWhite, dense);
                view.Entry.SetWake(glow.WakeLuminance, glow.WakeColour, _look.Plasma.WakeLength(flight.AirSpeed, flight.Air.Density, radius), dense);
                view.Entry.SetSparks(Mathf.Min(settings.MaxSparkRate, rate * settings.SparksPerKilogram), settings.SparkSpeed, _sparkColour,
                    settings.SparkLuminance);
                // Seen from the cockpit the capsule's shell is hidden: its outside light must not flood the cabin (the cabin has its own,
                // through the windows: CockpitPlasmaLightPresenter).
                view.Entry.SetLight(glow.ShockColour, InCabin(vehicle) ? 0f : glow.ShockLuminance * settings.LightLumensPerNit);
            }

            // Vehicles no longer drawn forget their ablation history.
            _gone.Clear();
            foreach (int id in _ablation.Keys)
            {
                if (!_drawn.Contains(id))
                {
                    _gone.Add(id);
                }
            }

            for (int i = 0; i < _gone.Count; i++)
            {
                _ablation.Remove(_gone[i]);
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
            // The vehicle's axis (its body +Z, scene +Y of its view): a heat shield's face looks down it.
            Vector3 apex = pose.up;
            int shield = -1;
            IReadOnlyList<IPartReader> parts = vehicle.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                float r = Radius(parts[i].DefinitionId);
                radius = Mathf.Max(radius, r);
                Vector3 at = pose.TransformPoint(SceneSpace.ToScene(parts[i].Position));
                front = Mathf.Max(front, Vector3.Dot(at - centre, -downstream) + 0.5f * r);
                if (shield < 0 && IsShield(parts[i].DefinitionId))
                {
                    shield = i;
                }
            }

            Vector3 origin = centre - downstream * front;
            view.Entry.SetPose(origin, downstream, radius);

            // The shock cap stands off the heat shield's face when the shield faces the flow (at the trim angle of attack it hugs the
            // shield, not the flow's front-most point); turned away, it stands off whatever leads, on the flow's axis.
            Vector3 capCentre = origin, capAxis = downstream;
            if (shield >= 0)
            {
                Vector3 face = pose.TransformPoint(SceneSpace.ToScene(parts[shield].Position)) - apex * (0.5f * Length(parts[shield].DefinitionId));
                float onShield = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_look.Settings.ShockOnShieldFrom, _look.Settings.ShockOnShieldFull, Vector3.Dot(-apex, -downstream)));
                capCentre = Vector3.Lerp(origin, face, onShield);
                capAxis = Vector3.Slerp(downstream, apex, onShield).normalized;
            }

            view.Entry.SetShockPose(capCentre, capAxis);
        }

        void GlowParts(VehicleView view, IVehicleReader vehicle, double shieldTemperature)
        {
            EntryEffectsSettings settings = _look.Settings;
            IReadOnlyList<IPartReader> parts = vehicle.Parts;
            for (int i = 0; i < parts.Count && i < view.Parts.Count; i++)
            {
                IPartReader part = parts[i];
                Color radiance;
                if (IsShield(part.DefinitionId))
                {
                    float kelvin = (float)shieldTemperature;
                    radiance = kelvin > settings.GlowOnset ? _look.Incandescence.Radiance(kelvin, settings.Emissivity * settings.ShieldVisibility) : Color.black;
                    _brightestShield = Mathf.Max(_brightestShield, Luminance(radiance));
                }
                else
                {
                    // The windward skin of a structural part is far hotter than its lumped temperature: it glows from part-way to its
                    // limit, white-orange as it reaches it (and fails).
                    double limit = _parts.Get(part.DefinitionId).Thermal.MaxTemperature;
                    float share = limit > 0 ? (float)(part.Temperature / limit) : 0f;
                    float rise = Mathf.Clamp01((share - settings.SkinGlowStart) / Mathf.Max(1e-3f, 1f - settings.SkinGlowStart));
                    radiance = rise > 0f
                        ? _look.Incandescence.Radiance(Mathf.Lerp(settings.GlowOnset, settings.SkinGlowAtLimit, rise), settings.Emissivity)
                        : Color.black;
                }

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

        /// <summary>The camera is inside this vehicle's cabin (its shell hidden): its outside light stays outside.</summary>
        bool InCabin(IVehicleReader vehicle) => _cabin.Shown && _cabin.Vehicle == vehicle.Id;

        static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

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

        float Length(string definitionId)
        {
            if (!_length.TryGetValue(definitionId, out float length))
            {
                length = (float)_parts.Get(definitionId).Length;
                _length[definitionId] = length;
            }

            return length;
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
