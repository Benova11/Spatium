using Spatium.Core.Bodies;
using Spatium.Core.Comms;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Power;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The living vehicle's facts the §13 hints read (<see cref="HintSystemsState"/>), from Core's read-outs of the active vehicle: the wings and
    /// their load limit (part data), the shadow, the link's occulter, the dead-band, CO2 removal and the crew. Re-read every
    /// <see cref="HudSettings.HintSystemsPeriod"/> real seconds and only at or below the hint warp limit (the read-outs walk the path ahead and
    /// allocate; a hint does not start above the limit anyway).
    /// </summary>
    public sealed class HintSystemsFacts
    {
        readonly IUniverseReader _universe;
        readonly IPowerReadouts _power;
        readonly ILifeSupportReadouts _life;
        readonly ICommsReadouts _comms;
        readonly IAttitudePropellantReadouts _rcs;
        readonly IPartCatalog _parts;
        readonly IBodyPresentationCatalog _bodies;
        double _wait;

        public HintSystemsFacts(IUniverseReader universe, IPowerReadouts power, ILifeSupportReadouts life, ICommsReadouts comms, IAttitudePropellantReadouts rcs,
            IPartCatalog parts, IBodyPresentationCatalog bodies)
        {
            _universe = universe;
            _power = power;
            _life = life;
            _comms = comms;
            _rcs = rcs;
            _parts = parts;
            _bodies = bodies;
        }

        /// <summary>The facts as last read.</summary>
        public HintSystemsState State { get; private set; } = Empty;

        /// <summary>The crew of the active vehicle is lost (the hints clear as for a lost vehicle).</summary>
        public bool CrewLost { get; private set; }

        static HintSystemsState Empty => new HintSystemsState { ShadowBody = string.Empty, LosBehindBody = string.Empty };

        /// <summary>
        /// Re-reads when the period is up and <paramref name="readable"/> (at or below the warp limit); <paramref name="launched"/> and
        /// <paramref name="thrusting"/> from the flight read model.
        /// </summary>
        public void Refresh(double realSeconds, double period, bool readable, bool launched, bool thrusting)
        {
            _wait -= realSeconds;
            if (_wait > 0 || !readable)
            {
                return;
            }

            _wait = period;
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                State = Empty;
                CrewLost = false;
                return;
            }

            HintSystemsState state = Empty;
            bool lost = false;
            if (_power.TryGet(vehicle.Id, out PowerReadout power))
            {
                state.ShadowBody = power.InShadow ? Name(power.ShadowBody) : string.Empty;
                state.WingsStowedCoast = launched && !thrusting && vehicle.Situation != Situation.Landed && AllStowed(power)
                                         && vehicle.ProperAcceleration.Magnitude < LowestWingLimit(vehicle);
                state.WingsUnderHalf = !power.InShadow && UnderHalf(power);
            }

            if (_comms.TryGet(vehicle.Id, out CommsReadout comms) && comms.Link.Tier == LinkTier.None && !comms.Link.Occulter.IsNone)
            {
                state.LosBehindBody = Name(comms.Link.Occulter);
            }

            if (_rcs.TryGet(vehicle.Id, out AttitudePropellantReadout rcs))
            {
                state.DeadBandSet = !rcs.Automatic;
            }

            if (_life.TryGet(vehicle.Id, out LifeSupportReadout life) && life.Crew > 0)
            {
                state.RemovalStopped = launched && !life.Removal;
                lost = life.Condition == CrewCondition.Lost;
            }

            State = state;
            CrewLost = lost;
        }

        string Name(BodyId body) => body.IsNone ? string.Empty : _bodies.Get(body).DisplayName;

        static bool AllStowed(in PowerReadout power)
        {
            var wings = power.Wings;
            if (wings == null || wings.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < wings.Count; i++)
            {
                if (wings[i].Target != DeployTarget.Stowed || wings[i].Extension > 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Deployed wings whose mean |sin ψ| is under one half: under half their output (output ∝ sin ψ).</summary>
        static bool UnderHalf(in PowerReadout power)
        {
            var wings = power.Wings;
            int deployed = 0;
            double sum = 0;
            for (int i = 0; wings != null && i < wings.Count; i++)
            {
                if (wings[i].Target == DeployTarget.Deployed && wings[i].Extension >= 1)
                {
                    deployed++;
                    sum += System.Math.Abs(wings[i].SinPsi);
                }
            }

            return deployed > 0 && sum / deployed < 0.5;
        }

        /// <summary>The lowest load limit among the vehicle's solar wings (Core's part data), m/s².</summary>
        double LowestWingLimit(IVehicleReader vehicle)
        {
            double limit = double.PositiveInfinity;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                var modules = _parts.Get(vehicle.Parts[i].DefinitionId).Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is SolarPanelModuleDefinition wing && wing.LoadLimit < limit)
                    {
                        limit = wing.LoadLimit;
                    }
                }
            }

            return limit;
        }
    }
}
