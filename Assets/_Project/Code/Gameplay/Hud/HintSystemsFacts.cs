using Spatium.Core.Assembly;
using Spatium.Core.Flight;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The living vehicle's facts the §13 hints read (<see cref="HintSystemsState"/>), from the systems read model (<see cref="ISystemsReadModel"/>:
    /// Core's read-outs, cached a few times a second) and the jettison verdict — no read-out of its own: the wings stowed where Core says a
    /// deploy would act now, the shadow's body, the body hiding the stations, the dead-band off AUTO, CO2 removal stopped, landed with the wings
    /// along the Sun, an early jettison armed. And the numbers the hints quote, each from its one home: the CO2 rise with nothing removing it
    /// (the life-support read-out), the dead-band cost of the tightest step against the coasting one (the limit-cycle rule, rate ∝ 1/dead-band),
    /// the capsule's recovery wait (the mission timeline).
    /// </summary>
    public sealed class HintSystemsFacts
    {
        readonly ISystemsReadModel _systems;
        readonly ISeparationVerdictModel _verdict;
        readonly IFlightHudModel _hud;

        public HintSystemsFacts(ISystemsReadModel systems, ISeparationVerdictModel verdict, IFlightHudModel hud, FlightControlSettings flight,
            AttitudePropellantSettings rcs, MissionTimeline timeline)
        {
            _systems = systems;
            _verdict = verdict;
            _hud = hud;
            TightDeadBand = Tightest(flight);
            CoastingDeadBand = rcs.CoastingDeadBand;
            // The settled hold's rate is inversely proportional to the dead-band (LimitCycle.MassRate): the tight step's cost in coasting holds.
            TightCostRatio = LimitCycle.MassRate(1, 1, 1, 1, 1, TightDeadBand, 1) / LimitCycle.MassRate(1, 1, 1, 1, 1, CoastingDeadBand, 1);
            RecoveryWait = timeline.RecoveryWait;
        }

        /// <summary>The facts now.</summary>
        public HintSystemsState State { get; private set; } = Empty;

        /// <summary>The crew of the active vehicle is lost (the hints clear as for a lost vehicle).</summary>
        public bool CrewLost { get; private set; }

        /// <summary>The tightest dead-band step and the coasting AUTO dead-band, rad; how many coasting holds the tight one costs.</summary>
        public double TightDeadBand { get; }

        public double CoastingDeadBand { get; }
        public double TightCostRatio { get; }

        /// <summary>The CO2 rise with nothing removing it, Pa/s (NaN without a cabin).</summary>
        public double CarbonDioxideRise { get; private set; } = double.NaN;

        /// <summary>The capsule's recovery wait after splashdown, s (the timeline's).</summary>
        public double RecoveryWait { get; }

        static HintSystemsState Empty => new HintSystemsState { ShadowBody = string.Empty, LosBehindBody = string.Empty };

        /// <summary>Reads the frame's facts; <paramref name="launched"/> from the flight read model.</summary>
        public void Refresh(bool launched)
        {
            HintSystemsState state = Empty;
            bool lost = false;
            if (_systems.HasVehicle)
            {
                bool coasting = launched && !(_hud.Thrust > 0) && _systems.Regime == SystemsRegime.Flight;
                if (_systems.HasAppendages)
                {
                    AppendageFamily wings = _systems.Appendages.Wings;
                    // Core's actionability: stowed, at rest, and a deploy would act now (power, shroud and load limit all clear).
                    state.WingsStowedCoast = coasting && wings.Count > 0 && wings.Deployed == 0 && !wings.Moving && wings.Refusal == DeployRefusal.None;
                }

                if (_systems.HasPower)
                {
                    PowerReadout power = _systems.Power;
                    state.ShadowBody = power.InShadow ? _systems.ShadowBodyName : string.Empty;
                    state.WingsUnderHalf = !power.InShadow && UnderHalf(in power);
                }

                state.LosBehindBody = _systems.HasComms && _systems.Comms.Link.Tier == Spatium.Core.Comms.LinkTier.None ? _systems.OcculterName : string.Empty;
                state.DeadBandSet = _systems.HasRcs && !_systems.Rcs.Automatic;
                if (_systems.HasLife && _systems.Life.Crew > 0)
                {
                    state.RemovalStopped = launched && !_systems.Life.Removal;
                    lost = _systems.Life.Condition == CrewCondition.Lost;
                    CarbonDioxideRise = _systems.Life.CarbonDioxideRise;
                }

                SeparationVerdictKind verdict = _verdict.Verdict.Kind;
                state.EarlyJettisonArmed = _hud.Staging.ConfirmArmed
                                           && (verdict == SeparationVerdictKind.ShortOfRecovery || verdict == SeparationVerdictKind.DeadBeforeInterface);
            }

            state.TightDeadBand = TightDeadBand;
            state.CoastingDeadBand = CoastingDeadBand;
            state.TightCostRatio = TightCostRatio;
            state.CarbonDioxideRise = CarbonDioxideRise;
            state.RecoveryWait = RecoveryWait;
            State = state;
            CrewLost = lost;
        }

        /// <summary>Deployed wings whose mean |sin ψ| is under one half: under half their output (output ∝ sin ψ, Core's wing rule).</summary>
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

        static double Tightest(FlightControlSettings flight)
        {
            double tightest = double.PositiveInfinity;
            for (int i = 0; i < flight.DeadBandSteps; i++)
            {
                tightest = System.Math.Min(tightest, flight.DeadBandStep(i));
            }

            return tightest;
        }
    }
}
