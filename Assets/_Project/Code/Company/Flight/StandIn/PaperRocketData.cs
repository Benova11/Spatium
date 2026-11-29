using System.Collections.Generic;

namespace Spatium.Company.Flight.StandIn
{
    /// <summary>Where the stand-in's physics numbers come from (one home: <see cref="PaperRocketData"/>).</summary>
    public interface IPaperRocketTunablesSource
    {
        PaperRocketTunables Load();
    }

    /// <summary>
    /// The paper game's physics numbers (<c>tools/paper/year-one.html</c>, 2026-11-29): Torch / Halcyon / Vela, the 8 t and 2 t tank
    /// steps, the destinations' requirements (low orbit 9.4 km/s, polar 9.8, high 11.85, Moon transfer 12.55), the loss model and the
    /// variation bands.
    /// </summary>
    public sealed class PaperRocketData : IPaperRocketTunablesSource
    {
        public PaperRocketTunables Load()
        {
            var engines = new[]
            {
                new PaperEngine("torch", 200, 222, 300, 325, 0.30),
                new PaperEngine("hal", 300, 330, 318, 345, 0.45),
                new PaperEngine("vela", 0, 75, 0, 350, 0.11),
            };
            var stages = new[]
            {
                new PaperStage(8, 0.048, 0.25, 7.5, 1.5),
                new PaperStage(2, 0.058, 0.15, 0.0, 1.2),
            };
            var fairings = new Dictionary<string, double> { { "std", 0.30 }, { "wide", 0.60 } };
            var destinations = new Dictionary<string, double> { { "leo", 9400 }, { "polar", 9800 }, { "high", 11850 }, { "moon", 12550 } };
            return new PaperRocketTunables(engines, stages, fairings, destinations,
                liftoffFloor: 1.2, liftoffReference: 1.4, lossPerThrustToWeightMs: 600, gainPerThrustToWeightMs: 150, gainCap: 0.4,
                upperReference: 0.6, upperLossPerThrustToWeightMs: 500, thrustDispersion: 0.02, ispDispersion: 0.01, massDispersion: 0.015,
                shortfallSamples: 300, shortfallSampleSeed: 12345, payloadSearchCeilingT: 30, maxPayloadIterations: 36, marginPayloadIterations: 30);
        }
    }
}
