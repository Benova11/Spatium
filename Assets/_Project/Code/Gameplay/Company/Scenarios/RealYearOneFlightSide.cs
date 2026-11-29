using System;
using System.Collections.Generic;
using Spatium.Company.Flight;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Company.Proving;

namespace Spatium.Gameplay.Company.Scenarios
{
    /// <summary>
    /// An engine a scenario offers that the parts catalogue does not have yet, stated as a variant of one it has (immutable, SI): the
    /// base part with another thrust, specific impulse and dry mass; everything else the base engine's.
    /// </summary>
    public sealed class EngineVariant
    {
        public EngineVariant(string partId, string name, string basePartId, double vacuumThrust, double vacuumIsp, double seaLevelIsp, double dryMass)
        {
            PartId = partId;
            Name = name;
            BasePartId = basePartId;
            VacuumThrust = vacuumThrust;
            VacuumIsp = vacuumIsp;
            SeaLevelIsp = seaLevelIsp;
            DryMass = dryMass;
        }

        public string PartId { get; }
        public string Name { get; }
        public string BasePartId { get; }

        /// <summary>N.</summary>
        public double VacuumThrust { get; }

        /// <summary>s.</summary>
        public double VacuumIsp { get; }

        public double SeaLevelIsp { get; }

        /// <summary>kg.</summary>
        public double DryMass { get; }
    }

    /// <summary>A scenario in the flight side's terms (immutable): the sheet table, the flights' variation, and the engines to add to the catalogue.</summary>
    public sealed class CompanyFlightSide
    {
        public CompanyFlightSide(SheetMappingSettings mapping, FlightVariationSettings variation, IReadOnlyList<EngineVariant> engineVariants)
        {
            Mapping = mapping ?? throw new ArgumentNullException(nameof(mapping));
            Variation = variation ?? throw new ArgumentNullException(nameof(variation));
            EngineVariants = engineVariants ?? Array.Empty<EngineVariant>();
        }

        public SheetMappingSettings Mapping { get; }
        public FlightVariationSettings Variation { get; }
        public IReadOnlyList<EngineVariant> EngineVariants { get; }
    }

    /// <summary>Where a scenario's flight-side table comes from (beside <c>IScenarioSource</c>, which is the company's half of the same scenario).</summary>
    public interface ICompanyFlightSideSource
    {
        /// <param name="site">The launch site the destinations are flown from (a due-east orbit's tilt is its latitude).</param>
        /// <param name="dataId">The identity of the parts, site and settings the table is used with (the composition root's; part of every proof's fingerprint).</param>
        CompanyFlightSide Load(ILaunchSite site, string dataId);
    }

    /// <summary>
    /// <c>year-one-real</c> in parts terms (S8 T3) — the other half of <c>Spatium.Company.Scenarios.RealYearOneScenario</c>, whose summary
    /// states the same table in words; the recorded stand-in the year was tuned on (<c>Tests/EditMode/Company/Support/RealNumbers</c>)
    /// mirrors it. A code table for now, as the scenario is; both move to ScriptableObjects together.
    /// <para>3.7 m parts. Booster tank steps 1–5 are 32, 38, 48, 54 and 64 m; upper tank steps 1–2 are 6 and 12 m. Torch is
    /// <c>engine_booster</c>, Vela <c>engine_vacuum</c>, Halcyon a stated variant of <c>engine_booster</c> (980 kN, 347/318 s, 540 kg).
    /// One nose cover, <c>fairing_3m7</c>. Low orbit is 200 km due east from the site, polar 200 km at 90°; high orbit is the low-orbit
    /// ascent and a transfer burn to a 35 786 km apogee that no flight proves yet (vis-viva, below).</para>
    /// </summary>
    public sealed class RealYearOneFlightSide : ICompanyFlightSideSource
    {
        public const string HalcyonPartId = "engine_booster_sc";

        const double StageDiameter = 3.7, OrbitAltitude = 200000.0, HighApogeeAltitude = 35786000.0;

        /// <summary>The lowest lift-off thrust-to-weight flown: the lower edge of the hall estimate's fit.</summary>
        const double LiftoffFloor = 1.03;

        /// <summary>A design that carries nothing is still drawn for this payload, kg; a proof's trim flies this share of the estimated payload.</summary>
        const double MinimumDrawnPayload = 100, TrimPayloadShare = 0.9;

        /// <summary>
        /// One flight's variation in the speed it has left, m/s (after lift-off, after staging, in the upper stage's burn). Not from the
        /// simulation (its flights do not vary yet): chosen so 40 m/s to spare falls short about one flight in six (UX year-one §3).
        /// </summary>
        const double LiftoffHalfWidth = 60, BoosterHalfWidth = 60, UpperHalfWidth = 40;

        /// <summary>The reserve share one m/s is worth when a nominal has nothing to spare (about 1 % of a 3.5 km/s upper stage per 35 m/s).</summary>
        const double ReserveSharePerMs = 1.0 / 3500;

        const int ShortfallSamples = 300;
        const uint ShortfallSampleSeed = 12345;

        readonly IBodyCatalog _bodies;

        public RealYearOneFlightSide(IBodyCatalog bodies)
        {
            _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
        }

        public CompanyFlightSide Load(ILaunchSite site, string dataId)
        {
            if (site == null) throw new ArgumentNullException(nameof(site));
            double dueEast = System.Math.Abs(site.Location.Latitude);
            var mapping = new SheetMappingSettings(dataId,
                new[] { SheetStageRule.Table(StageDiameter, new[] { 32.0, 38, 48, 54, 64 }), SheetStageRule.Table(StageDiameter, new[] { 6.0, 12 }) },
                new[] { new SheetPart("torch", "Torch", "engine_booster"), new SheetPart("hal", "Halcyon", HalcyonPartId), new SheetPart("vela", "Vela", "engine_vacuum") },
                new[] { new SheetPart("std", "Standard nose cover", "fairing_3m7") },
                new[]
                {
                    new FlightDestination("leo", OrbitAltitude, dueEast, 0, true),
                    new FlightDestination("polar", OrbitAltitude, 90 * MathD.DegreesToRadians, 0, true),
                    new FlightDestination("high", OrbitAltitude, dueEast, TransferBurn(_bodies.Get(site.Body)), false),
                },
                LiftoffFloor, MinimumDrawnPayload, TrimPayloadShare);
            var variation = new FlightVariationSettings(LiftoffHalfWidth, BoosterHalfWidth, UpperHalfWidth, ReserveSharePerMs, ShortfallSamples, ShortfallSampleSeed);
            var halcyon = new EngineVariant(HalcyonPartId, "Staged-combustion booster engine", "engine_booster", 980000, 347, 318, 540);
            return new CompanyFlightSide(mapping, variation, new[] { halcyon });
        }

        /// <summary>From the circular parking orbit to the transfer ellipse: √(μ(2/r₁ − 1/a)) − √(μ/r₁) (vis-viva).</summary>
        static double TransferBurn(CelestialBodyDefinition body)
        {
            double mu = body.GravitationalParameter, r1 = body.Radius + OrbitAltitude, a = 0.5 * (r1 + body.Radius + HighApogeeAltitude);
            return System.Math.Sqrt(mu * (2 / r1 - 1 / a)) - System.Math.Sqrt(mu / r1);
        }
    }

    /// <summary>Adds a scenario's engine variants to a parts catalogue (a new catalogue; the given one is not changed).</summary>
    public static class PartCatalogVariants
    {
        public static PartCatalog With(PartCatalog parts, IReadOnlyList<EngineVariant> variants)
        {
            if (parts == null) throw new ArgumentNullException(nameof(parts));
            var all = new List<PartDefinition>(parts.Parts);
            foreach (EngineVariant variant in variants)
            {
                if (parts.TryGet(variant.PartId, out _))
                {
                    continue; // the catalogue has caught up: its own part is the engine
                }

                PartDefinition basePart = parts.Get(variant.BasePartId);
                EngineModuleDefinition engine = null;
                foreach (IPartModuleDefinition module in basePart.Modules)
                {
                    engine = module as EngineModuleDefinition ?? engine;
                }

                if (engine == null)
                {
                    throw new ArgumentException($"'{variant.BasePartId}' is not an engine: '{variant.PartId}' cannot be a variant of it.", nameof(variants));
                }

                var varied = new EngineModuleDefinition(variant.VacuumThrust, variant.VacuumIsp, variant.SeaLevelIsp, engine.MinThrottle, engine.Propellants,
                    engine.GimbalRange, engine.Restarts, engine.SpoolTime);
                all.Add(new PartDefinition(variant.PartId, variant.Name, variant.DryMass, basePart.Radius, basePart.Length, basePart.CentreOfMassOffset,
                    basePart.AttachNodes, new IPartModuleDefinition[] { varied }, basePart.Aero, basePart.Structure, basePart.Thermal));
            }

            return new PartCatalog(all);
        }
    }
}
