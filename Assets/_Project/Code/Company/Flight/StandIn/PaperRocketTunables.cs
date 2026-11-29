using System;
using System.Collections.Generic;

namespace Spatium.Company.Flight.StandIn
{
    /// <summary>An engine's physics in the paper model: thrust in kN (sea level, vacuum), Isp in s (sea level, vacuum), mass in t.</summary>
    public sealed class PaperEngine
    {
        public PaperEngine(string id, double thrustSeaLevelKn, double thrustVacuumKn, double ispSeaLevelS, double ispVacuumS, double massT)
        {
            Id = id;
            ThrustSeaLevelKn = thrustSeaLevelKn;
            ThrustVacuumKn = thrustVacuumKn;
            IspSeaLevelS = ispSeaLevelS;
            IspVacuumS = ispVacuumS;
            MassT = massT;
        }

        public string Id { get; }
        public double ThrustSeaLevelKn { get; }
        public double ThrustVacuumKn { get; }
        public double IspSeaLevelS { get; }
        public double IspVacuumS { get; }
        public double MassT { get; }
    }

    /// <summary>A stage's tank and structure in the paper model: propellant per tank step (t), dry mass fraction of propellant, fixed dry mass (t), tank length.</summary>
    public sealed class PaperStage
    {
        public PaperStage(double propellantPerStepT, double dryFraction, double fixedDryT, double baseLengthM, double lengthPerStepM)
        {
            PropellantPerStepT = propellantPerStepT;
            DryFraction = dryFraction;
            FixedDryT = fixedDryT;
            BaseLengthM = baseLengthM;
            LengthPerStepM = lengthPerStepM;
        }

        public double PropellantPerStepT { get; }
        public double DryFraction { get; }
        public double FixedDryT { get; }
        public double BaseLengthM { get; }
        public double LengthPerStepM { get; }
    }

    /// <summary>
    /// The paper game's flight physics as tunables (<c>tools/paper/year-one.html</c>: <c>DEST.req</c>, <c>ENGINES</c> thrust/Isp/mass,
    /// <c>T.s1Step…upperLossPerTw</c>, <c>T.disp</c>, <c>T.fairing.mass</c>). Paper units inside the stand-in (t, kN, m/s); the contract is
    /// in kg. The tank lengths are not in the paper game: they are invented so the sheet can show metres (UX spec §4.2), fitted to the
    /// mock-up's 18.0 m for Wren's 7-step booster and 7.2 m for its 6-step upper stage.
    /// </summary>
    public sealed class PaperRocketTunables
    {
        public PaperRocketTunables(IReadOnlyList<PaperEngine> engines, IReadOnlyList<PaperStage> stages, IReadOnlyDictionary<string, double> fairingMassT,
            IReadOnlyDictionary<string, double> destinationRequirementMs, double liftoffFloor, double liftoffReference, double lossPerThrustToWeightMs,
            double gainPerThrustToWeightMs, double gainCap, double upperReference, double upperLossPerThrustToWeightMs, double thrustDispersion,
            double ispDispersion, double massDispersion, int shortfallSamples, uint shortfallSampleSeed, double payloadSearchCeilingT,
            int maxPayloadIterations, int marginPayloadIterations)
        {
            Engines = engines ?? Array.Empty<PaperEngine>();
            Stages = stages ?? Array.Empty<PaperStage>();
            FairingMassT = fairingMassT;
            DestinationRequirementMs = destinationRequirementMs;
            LiftoffFloor = liftoffFloor;
            LiftoffReference = liftoffReference;
            LossPerThrustToWeightMs = lossPerThrustToWeightMs;
            GainPerThrustToWeightMs = gainPerThrustToWeightMs;
            GainCap = gainCap;
            UpperReference = upperReference;
            UpperLossPerThrustToWeightMs = upperLossPerThrustToWeightMs;
            ThrustDispersion = thrustDispersion;
            IspDispersion = ispDispersion;
            MassDispersion = massDispersion;
            ShortfallSamples = shortfallSamples;
            ShortfallSampleSeed = shortfallSampleSeed;
            PayloadSearchCeilingT = payloadSearchCeilingT;
            MaxPayloadIterations = maxPayloadIterations;
            MarginPayloadIterations = marginPayloadIterations;
        }

        public IReadOnlyList<PaperEngine> Engines { get; }

        /// <summary>Booster, then upper stage.</summary>
        public IReadOnlyList<PaperStage> Stages { get; }

        public IReadOnlyDictionary<string, double> FairingMassT { get; }

        /// <summary>Speed change to reach each destination, m/s, including gravity and air losses at the reference lift-off thrust-to-weight.</summary>
        public IReadOnlyDictionary<string, double> DestinationRequirementMs { get; }

        public double LiftoffFloor { get; }
        public double LiftoffReference { get; }
        public double LossPerThrustToWeightMs { get; }
        public double GainPerThrustToWeightMs { get; }
        public double GainCap { get; }
        public double UpperReference { get; }
        public double UpperLossPerThrustToWeightMs { get; }

        /// <summary>Half-widths of the triangular variation of thrust, Isp and dry mass (fractions).</summary>
        public double ThrustDispersion { get; }

        public double IspDispersion { get; }
        public double MassDispersion { get; }
        public int ShortfallSamples { get; }
        public uint ShortfallSampleSeed { get; }
        public double PayloadSearchCeilingT { get; }
        public int MaxPayloadIterations { get; }
        public int MarginPayloadIterations { get; }

        public PaperEngine Engine(string id)
        {
            for (var i = 0; i < Engines.Count; i++)
                if (Engines[i].Id == id)
                    return Engines[i];
            throw new ArgumentException($"The paper rocket has no engine '{id}'.");
        }
    }
}
