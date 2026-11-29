using System;
using System.Collections.Generic;
using Spatium.Company.State;

namespace Spatium.Company.Definitions
{
    /// <summary>The company's first rocket: its sheet, the orbits it has proven and its flights before the year.</summary>
    public sealed class StartingDesign
    {
        public StartingDesign(string name, DesignSheet sheet, IReadOnlyList<string> provenDestinations, int flightsBefore)
        {
            Name = name;
            Sheet = sheet;
            ProvenDestinations = provenDestinations ?? Array.Empty<string>();
            FlightsBefore = flightsBefore;
        }

        public string Name { get; }
        public DesignSheet Sheet { get; }
        public IReadOnlyList<string> ProvenDestinations { get; }
        public int FlightsBefore { get; }
    }

    /// <summary>
    /// A whole scenario as data: names, tunables, content and the rival's script. New content (a job, an engine, a shell) is an
    /// entry here, not code (rules Sec.7). Sprint 8 can build it from ScriptableObjects through a mapper; the rules never see one.
    /// </summary>
    public sealed class ScenarioDefinition
    {
        public ScenarioDefinition(string id, ScenarioNames names, CompanyTunables tunables, IReadOnlyList<DestinationDefinition> destinations,
            IReadOnlyList<EngineDefinition> engines, IReadOnlyList<FairingDefinition> fairings, IReadOnlyList<JobDefinition> jobs, RivalDefinition rival,
            ConstellationDefinition constellation, IReadOnlyList<MarketDefinition> markets, StartingDesign startingDesign,
            IReadOnlyList<OpeningFlightDefinition> openingFlights)
        {
            Id = id;
            Names = names;
            Tunables = tunables;
            Destinations = destinations ?? Array.Empty<DestinationDefinition>();
            Engines = engines ?? Array.Empty<EngineDefinition>();
            Fairings = fairings ?? Array.Empty<FairingDefinition>();
            Jobs = jobs ?? Array.Empty<JobDefinition>();
            Rival = rival;
            Constellation = constellation;
            Markets = markets ?? Array.Empty<MarketDefinition>();
            StartingDesign = startingDesign;
            OpeningFlights = openingFlights ?? Array.Empty<OpeningFlightDefinition>();
        }

        public string Id { get; }
        public ScenarioNames Names { get; }
        public CompanyTunables Tunables { get; }
        public IReadOnlyList<DestinationDefinition> Destinations { get; }

        /// <summary>In sheet order: the chief engineer tries booster engines and upper engines in this order.</summary>
        public IReadOnlyList<EngineDefinition> Engines { get; }

        public IReadOnlyList<FairingDefinition> Fairings { get; }
        public IReadOnlyList<JobDefinition> Jobs { get; }
        public RivalDefinition Rival { get; }
        public ConstellationDefinition Constellation { get; }
        public IReadOnlyList<MarketDefinition> Markets { get; }
        public StartingDesign StartingDesign { get; }

        /// <summary>Scripted flights on the first day (none in the paper game; Relay-1 in year one).</summary>
        public IReadOnlyList<OpeningFlightDefinition> OpeningFlights { get; }

        public DestinationDefinition Destination(string id) => Find(Destinations, d => d.Id == id, "destination", id);
        public EngineDefinition Engine(string id) => Find(Engines, e => e.Id == id, "engine", id);
        public FairingDefinition Fairing(string id) => Find(Fairings, f => f.Id == id, "nose cover", id);
        public JobDefinition Job(string id) => Find(Jobs, j => j.Id == id, "job", id);

        /// <summary>The market on a destination, or null when it has none (only low and polar orbit have market cargo).</summary>
        public MarketDefinition MarketAt(string destinationId)
        {
            for (var i = 0; i < Markets.Count; i++)
                if (Markets[i].DestinationId == destinationId)
                    return Markets[i];
            return null;
        }

        public bool HasEngine(string id)
        {
            for (var i = 0; i < Engines.Count; i++)
                if (Engines[i].Id == id)
                    return true;
            return false;
        }

        public bool HasFairing(string id)
        {
            for (var i = 0; i < Fairings.Count; i++)
                if (Fairings[i].Id == id)
                    return true;
            return false;
        }

        public bool HasDestination(string id)
        {
            for (var i = 0; i < Destinations.Count; i++)
                if (Destinations[i].Id == id)
                    return true;
            return false;
        }

        static T Find<T>(IReadOnlyList<T> list, Func<T, bool> match, string what, string id)
        {
            for (var i = 0; i < list.Count; i++)
                if (match(list[i]))
                    return list[i];
            throw new ArgumentException($"The scenario has no {what} '{id}'.");
        }
    }

    /// <summary>The constellation's customers and orbits.</summary>
    public sealed class ConstellationDefinition
    {
        public ConstellationDefinition(ConstellationTunables tunables, IReadOnlyList<CoverageBand> bands, IReadOnlyList<ShellDefinition> shells)
        {
            Tunables = tunables;
            Bands = bands ?? Array.Empty<CoverageBand>();
            Shells = shells ?? Array.Empty<ShellDefinition>();
        }

        public ConstellationTunables Tunables { get; }
        public IReadOnlyList<CoverageBand> Bands { get; }
        public IReadOnlyList<ShellDefinition> Shells { get; }

        public ShellDefinition Shell(string id)
        {
            for (var i = 0; i < Shells.Count; i++)
                if (Shells[i].Id == id)
                    return Shells[i];
            throw new ArgumentException($"The scenario has no shell '{id}'.");
        }

        public bool HasShell(string id)
        {
            for (var i = 0; i < Shells.Count; i++)
                if (Shells[i].Id == id)
                    return true;
            return false;
        }
    }
}
