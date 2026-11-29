using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Spatium.Core.Sheets
{
    /// <summary>One stage of a rocket sheet (immutable, SI): the tank's diameter and length, which engine and how many.</summary>
    public sealed class SheetStage
    {
        public SheetStage(double diameter, double tankLength, string engineId, int engineCount)
        {
            if (!(diameter > 0)) throw new ArgumentOutOfRangeException(nameof(diameter));
            if (!(tankLength > 0)) throw new ArgumentOutOfRangeException(nameof(tankLength));
            if (engineCount < 1) throw new ArgumentOutOfRangeException(nameof(engineCount));
            Diameter = diameter;
            TankLength = tankLength;
            EngineId = engineId ?? string.Empty;
            EngineCount = engineCount;
        }

        /// <summary>The stage's nominal diameter, m (a family of the parts table: 3.7, 9).</summary>
        public double Diameter { get; }

        /// <summary>The stage's propellant tank length, m (made from the family's sections).</summary>
        public double TankLength { get; }

        /// <summary>The engine's part id.</summary>
        public string EngineId { get; }

        public int EngineCount { get; }
    }

    /// <summary>
    /// A rocket described on a sheet (S7 T4; the Core mirror of the company game's <c>FlightSheet</c>, which references nothing): the stages
    /// bottom-up (the booster first), the payload it is drawn for and the nose cover. Everything else — tank sections, thrust structures,
    /// interstages, adapters, the stage list — follows from it by <see cref="ISheetVehicleBuilder"/>'s rule and the parts table.
    /// </summary>
    public interface IRocketSheet
    {
        string Name { get; }

        /// <summary>Bottom-up: the booster first.</summary>
        IReadOnlyList<SheetStage> Stages { get; }

        /// <summary>The payload the design is drawn for, kg.</summary>
        double PayloadMass { get; }

        /// <summary>The fairing's part id.</summary>
        string FairingId { get; }
    }

    /// <summary>The reference <see cref="IRocketSheet"/>: an immutable record.</summary>
    public sealed class RocketSheet : IRocketSheet
    {
        public RocketSheet(string name, IReadOnlyList<SheetStage> stages, double payloadMass, string fairingId)
        {
            if (stages == null || stages.Count == 0) throw new ArgumentException("A rocket has at least one stage.", nameof(stages));
            var copy = new SheetStage[stages.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = stages[i] ?? throw new ArgumentNullException(nameof(stages));
            }

            Stages = copy;
            PayloadMass = payloadMass;
            FairingId = fairingId ?? string.Empty;
            Name = string.IsNullOrEmpty(name) ? Describe(copy, payloadMass) : name;
        }

        public string Name { get; }
        public IReadOnlyList<SheetStage> Stages { get; }
        public double PayloadMass { get; }
        public string FairingId { get; }

        /// <summary>The same sheet drawn for <paramref name="payloadMass"/> kg (the name kept).</summary>
        public RocketSheet WithPayload(double payloadMass) => new RocketSheet(Name, Stages, payloadMass, FairingId);

        /// <summary>"3.7 m 48 m 9×engine_booster / 3.7 m 6 m 1×engine_vacuum / 15.4 t".</summary>
        static string Describe(SheetStage[] stages, double payloadMass)
        {
            var text = new StringBuilder();
            foreach (SheetStage stage in stages)
            {
                text.Append(stage.Diameter.ToString("0.#", CultureInfo.InvariantCulture)).Append(" m ")
                    .Append(stage.TankLength.ToString("0.#", CultureInfo.InvariantCulture)).Append(" m ")
                    .Append(stage.EngineCount).Append('×').Append(stage.EngineId).Append(" / ");
            }

            return text.Append((payloadMass / 1000).ToString("0.0", CultureInfo.InvariantCulture)).Append(" t").ToString();
        }
    }
}
