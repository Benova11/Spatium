using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Spatium.Company.Flight;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;

namespace Spatium.Gameplay.Company.Proving
{
    /// <summary>
    /// How one stage of the company's sheet is built from the parts (immutable, SI): its diameter and the tank length each step stands
    /// for — either a base and a length a step (<see cref="Linear"/>), or the lengths the parts' sections make, step 1 first
    /// (<see cref="Table"/>: 32, 38, 48, 54, 64 m).
    /// </summary>
    public sealed class SheetStageRule
    {
        readonly double[] _lengths;

        SheetStageRule(double diameter, double baseTankLength, double tankLengthPerStep, double[] lengths)
        {
            if (!(diameter > 0)) throw new ArgumentOutOfRangeException(nameof(diameter));
            Diameter = diameter;
            BaseTankLength = baseTankLength;
            TankLengthPerStep = tankLengthPerStep;
            _lengths = lengths;
        }

        /// <summary>Every whole step is a tank: <paramref name="baseTankLength"/> + steps × <paramref name="tankLengthPerStep"/> m.</summary>
        public static SheetStageRule Linear(double diameter, double baseTankLength, double tankLengthPerStep)
        {
            if (!(tankLengthPerStep > 0)) throw new ArgumentOutOfRangeException(nameof(tankLengthPerStep));
            return new SheetStageRule(diameter, baseTankLength, tankLengthPerStep, null);
        }

        /// <summary>Steps 1 … n are the tanks of <paramref name="tankLengths"/> m, ascending; no other step can be built.</summary>
        public static SheetStageRule Table(double diameter, IReadOnlyList<double> tankLengths)
        {
            if (tankLengths == null || tankLengths.Count == 0) throw new ArgumentException("A stage has at least one tank.", nameof(tankLengths));
            var lengths = new double[tankLengths.Count];
            for (int i = 0; i < lengths.Length; i++)
            {
                lengths[i] = tankLengths[i];
                if (!(lengths[i] > 0) || (i > 0 && lengths[i] <= lengths[i - 1])) throw new ArgumentException("Tank lengths ascend from above zero.", nameof(tankLengths));
            }

            return new SheetStageRule(diameter, 0, 0, lengths);
        }

        /// <summary>m (a family of the parts table).</summary>
        public double Diameter { get; }

        /// <summary>A linear rule's tank length at zero steps, m (may be negative when the first step is a shorter section); 0 for a table.</summary>
        public double BaseTankLength { get; }

        /// <summary>A linear rule's m a step; 0 for a table.</summary>
        public double TankLengthPerStep { get; }

        /// <summary>A table's lengths, step 1 first; empty for a linear rule.</summary>
        public IReadOnlyList<double> TankLengths => _lengths ?? Array.Empty<double>();

        /// <summary>False for a step the parts make no tank of (outside a table, or a linear rule's length of zero or less).</summary>
        public bool TryTankLength(int steps, out double length)
        {
            if (_lengths == null)
            {
                length = BaseTankLength + TankLengthPerStep * steps;
                return length > 0;
            }

            bool held = steps >= 1 && steps <= _lengths.Length;
            length = held ? _lengths[steps - 1] : 0;
            return held;
        }

        /// <summary>The steps of a tank <paramref name="length"/> m long (the nearest step).</summary>
        public int Steps(double length)
        {
            if (_lengths == null)
            {
                return (int)System.Math.Round((length - BaseTankLength) / TankLengthPerStep);
            }

            int nearest = 0;
            for (int i = 1; i < _lengths.Length; i++)
            {
                if (System.Math.Abs(_lengths[i] - length) < System.Math.Abs(_lengths[nearest] - length))
                {
                    nearest = i;
                }
            }

            return nearest + 1;
        }
    }

    /// <summary>
    /// A company id (an engine, a nose cover), its name on screen and the part it is in the catalogue — <see cref="PartId"/> empty for
    /// one the scenario offers and the parts do not have: a sheet with it cannot be built, and says so by name (gate-4 S1).
    /// </summary>
    public sealed class SheetPart
    {
        public SheetPart(string companyId, string name, string partId)
        {
            CompanyId = companyId ?? string.Empty;
            Name = string.IsNullOrEmpty(name) ? CompanyId : name;
            PartId = partId ?? string.Empty;
        }

        public string CompanyId { get; }
        public string Name { get; }
        public string PartId { get; }
    }

    /// <summary>
    /// A company destination as the flight side flies it (immutable, SI): the circular orbit an ascent is flown to, what the journey
    /// asks beyond that orbit (a transfer the prototype does not fly: counted off the estimate), and whether a proof is flown at all.
    /// </summary>
    public sealed class FlightDestination
    {
        public FlightDestination(string id, double altitude, double inclination, double deltaVBeyondOrbit, bool proven)
        {
            Id = id ?? string.Empty;
            Altitude = altitude;
            Inclination = inclination;
            DeltaVBeyondOrbit = deltaVBeyondOrbit;
            Proven = proven;
        }

        public string Id { get; }

        /// <summary>The ascent's circular orbit: altitude, m, and inclination, rad.</summary>
        public double Altitude { get; }

        public double Inclination { get; }

        /// <summary>Δv the destination needs after that orbit, m/s (0 for the orbit itself).</summary>
        public double DeltaVBeyondOrbit { get; }

        /// <summary>True when Prove flies it (low orbit, polar orbit); false when the estimate is all there is.</summary>
        public bool Proven { get; }

        public AscentTarget Target => new AscentTarget(Altitude, Inclination);
    }

    /// <summary>
    /// The table between the company's sheet and the simulation's (immutable; built by the composition root from the scenario's
    /// definitions): a rule per stage, the engines and nose covers by id, the destinations, and the few figures of the adapter's own.
    /// </summary>
    public sealed class SheetMappingSettings
    {
        public SheetMappingSettings(string dataId, IReadOnlyList<SheetStageRule> stages, IReadOnlyList<SheetPart> engines, IReadOnlyList<SheetPart> fairings,
            IReadOnlyList<FlightDestination> destinations, double liftoffFloor, double minimumDrawnPayload, double trimPayloadShare)
        {
            if (stages == null || stages.Count == 0) throw new ArgumentException("A sheet has at least one stage.", nameof(stages));
            if (destinations == null || destinations.Count == 0) throw new ArgumentException("At least one destination.", nameof(destinations));
            if (!(minimumDrawnPayload > 0)) throw new ArgumentOutOfRangeException(nameof(minimumDrawnPayload));
            if (!(trimPayloadShare > 0) || trimPayloadShare > 1) throw new ArgumentOutOfRangeException(nameof(trimPayloadShare));
            DataId = dataId ?? string.Empty;
            Stages = stages;
            Engines = engines ?? Array.Empty<SheetPart>();
            Fairings = fairings ?? Array.Empty<SheetPart>();
            Destinations = destinations;
            LiftoffFloor = liftoffFloor;
            MinimumDrawnPayload = minimumDrawnPayload;
            TrimPayloadShare = trimPayloadShare;
        }

        /// <summary>The identity of the parts and site data behind the table (a version the composition root gives): part of every proof's fingerprint.</summary>
        public string DataId { get; }

        /// <summary>Bottom-up: the booster first.</summary>
        public IReadOnlyList<SheetStageRule> Stages { get; }

        public IReadOnlyList<SheetPart> Engines { get; }
        public IReadOnlyList<SheetPart> Fairings { get; }

        /// <summary>The first that is proven is the reference a design's structure is drawn for (the heaviest job: low orbit).</summary>
        public IReadOnlyList<FlightDestination> Destinations { get; }

        /// <summary>The lowest lift-off thrust-to-weight the company is told a design flies with (the simulation itself lifts off above 1).</summary>
        public double LiftoffFloor { get; }

        /// <summary>A design that carries nothing is still drawn (its structure sized) for this payload, kg.</summary>
        public double MinimumDrawnPayload { get; }

        /// <summary>
        /// A proof's trim is flown at this share of the estimated payload (0–1]: a little under, so an estimate a few per cent high still
        /// trims at the first go and the payload search climbs from there, instead of a whole second trim at a lighter payload.
        /// </summary>
        public double TrimPayloadShare { get; }
    }

    /// <summary>The company's sheet as the simulation's, and back; and the company's destinations as targets.</summary>
    public interface ISheetMapping
    {
        /// <summary>The identity of the table and its data (<see cref="IFlightEstimator.ModelId"/>).</summary>
        string ModelId { get; }

        SheetMappingSettings Settings { get; }

        /// <summary>
        /// The rocket sheet of a company sheet drawn for <paramref name="payloadKg"/>. False, with <paramref name="problem"/> in plain
        /// words ("the parts have no Halcyon"), for a sheet the parts cannot make: an engine or nose cover they lack, a tank step no
        /// section makes, more stages than the table has rules for.
        /// </summary>
        bool TryToRocketSheet(FlightSheet sheet, double payloadKg, out RocketSheet rocket, out string problem);

        /// <summary>The company sheet of a rocket sheet made by <see cref="TryToRocketSheet"/> (tank lengths to the nearest step).</summary>
        FlightSheet ToFlightSheet(IRocketSheet sheet);

        /// <summary>Throws for a destination the table does not have.</summary>
        FlightDestination Destination(string destinationId);

        /// <summary>The destination a design's structure is drawn for: the first that is proven (the first of all when none is).</summary>
        FlightDestination Reference { get; }
    }

    public sealed class SheetMapping : ISheetMapping
    {
        public SheetMapping(SheetMappingSettings settings)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Reference = settings.Destinations[0];
            foreach (FlightDestination d in settings.Destinations)
            {
                if (d.Proven)
                {
                    Reference = d;
                    break;
                }
            }

            ModelDescription = Describe(settings);
            ModelId = "sim:" + Fnv1a64(ModelDescription).ToString("x16", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Short (gate-4 S9): <c>sim:</c> and a 64-bit hash of <see cref="ModelDescription"/> — it is in every proof's fingerprint, so in
        /// every record of a save and in every question the read models ask.
        /// </summary>
        public string ModelId { get; }

        /// <summary>Every figure of the table, readable (what <see cref="ModelId"/> hashes): for a log, when two models are to be told apart.</summary>
        public string ModelDescription { get; }

        /// <summary>FNV-1a 64 over the text's code units: stable across runs, builds and machines (unlike <c>string.GetHashCode</c>).</summary>
        static ulong Fnv1a64(string text)
        {
            ulong hash = 14695981039346656037UL;
            foreach (char c in text)
            {
                hash = (hash ^ (byte)(c & 0xFF)) * 1099511628211UL;
                hash = (hash ^ (byte)(c >> 8)) * 1099511628211UL;
            }

            return hash;
        }
        public SheetMappingSettings Settings { get; }
        public FlightDestination Reference { get; }

        public bool TryToRocketSheet(FlightSheet sheet, double payloadKg, out RocketSheet rocket, out string problem)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            rocket = null;
            if (sheet.Stages.Count > Settings.Stages.Count)
            {
                problem = $"the parts build {Count(Settings.Stages.Count)} stages, not {Count(sheet.Stages.Count)}";
                return false;
            }

            var stages = new SheetStage[sheet.Stages.Count];
            for (int k = 0; k < stages.Length; k++)
            {
                StageSheet s = sheet.Stages[k];
                SheetStageRule rule = Settings.Stages[k];
                if (!TryPartOf(Settings.Engines, s.EngineId, "engine", out string engine, out problem))
                {
                    return false;
                }

                if (!rule.TryTankLength(s.TankSteps, out double length))
                {
                    problem = $"the parts make no tank of that length for stage {Count(k + 1)} (step {Count(s.TankSteps)})";
                    return false;
                }

                stages[k] = new SheetStage(rule.Diameter, length, engine, s.EngineCount);
            }

            if (!TryPartOf(Settings.Fairings, sheet.FairingId, "nose cover", out string fairing, out problem))
            {
                return false;
            }

            rocket = new RocketSheet(null, stages, payloadKg, fairing);
            problem = string.Empty;
            return true;
        }

        public FlightSheet ToFlightSheet(IRocketSheet sheet)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            var stages = new StageSheet[sheet.Stages.Count];
            for (int k = 0; k < stages.Length; k++)
            {
                SheetStage s = sheet.Stages[k];
                stages[k] = new StageSheet(CompanyIdOf(Settings.Engines, s.EngineId, "engine"), s.EngineCount, Settings.Stages[k].Steps(s.TankLength));
            }

            return new FlightSheet(stages, CompanyIdOf(Settings.Fairings, sheet.FairingId, "nose cover"));
        }

        public FlightDestination Destination(string destinationId)
        {
            foreach (FlightDestination d in Settings.Destinations)
            {
                if (d.Id == destinationId)
                {
                    return d;
                }
            }

            throw new ArgumentException($"The flight side has no destination '{destinationId}'.", nameof(destinationId));
        }

        static string Count(int n) => n.ToString(CultureInfo.InvariantCulture);

        /// <summary>False with the reason when the table does not know the id, or knows it as something the parts do not have.</summary>
        static bool TryPartOf(IReadOnlyList<SheetPart> parts, string companyId, string what, out string partId, out string problem)
        {
            foreach (SheetPart p in parts)
            {
                if (p.CompanyId == companyId)
                {
                    partId = p.PartId;
                    problem = partId.Length > 0 ? string.Empty : "the parts have no " + p.Name;
                    return partId.Length > 0;
                }
            }

            partId = string.Empty;
            problem = $"the parts have no {what} '{companyId}'";
            return false;
        }

        static string CompanyIdOf(IReadOnlyList<SheetPart> parts, string partId, string what)
        {
            foreach (SheetPart p in parts)
            {
                if (p.PartId == partId && partId.Length > 0)
                {
                    return p.CompanyId;
                }
            }

            throw new ArgumentException($"The table has no {what} for part '{partId}'.");
        }

        /// <summary>Every figure of the table, readable: a change of any of them is another model (records made on the old one are stale).</summary>
        static string Describe(SheetMappingSettings s)
        {
            string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
            var text = new StringBuilder("sim:").Append(s.DataId);
            foreach (SheetStageRule r in s.Stages)
            {
                text.Append(";s").Append(N(r.Diameter)).Append(',').Append(N(r.BaseTankLength)).Append(',').Append(N(r.TankLengthPerStep));
                foreach (double length in r.TankLengths)
                {
                    text.Append('/').Append(N(length));
                }
            }

            foreach (SheetPart p in s.Engines)
            {
                text.Append(";e").Append(p.CompanyId).Append('=').Append(p.PartId);
            }

            foreach (SheetPart p in s.Fairings)
            {
                text.Append(";f").Append(p.CompanyId).Append('=').Append(p.PartId);
            }

            foreach (FlightDestination d in s.Destinations)
            {
                text.Append(";d").Append(d.Id).Append('=').Append(N(d.Altitude)).Append(',').Append(N(d.Inclination)).Append(',').Append(N(d.DeltaVBeyondOrbit))
                    .Append(d.Proven ? ",p" : ",e");
            }

            return text.Append(";t").Append(N(s.LiftoffFloor)).Append(',').Append(N(s.MinimumDrawnPayload)).Append(',').Append(N(s.TrimPayloadShare)).ToString();
        }
    }
}
