using System;
using System.Collections.Generic;
using Spatium.Company.Flight;
using Spatium.Company.Reading;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Flow;
using Spatium.Core.Flight;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;

namespace Spatium.Gameplay.Company.Watch
{
    /// <summary>
    /// A company flight to be watched (immutable; S8 T6): the flight's record exactly as the company booked it — a first flight's when
    /// its go was given (gate-4 B-2: the go is booked at once; only its reveal and its orbital records wait for the watching), the
    /// opening flight's when the company was founded.
    /// Its draw — how the day's variation left the reserve, and whether a part fails and at which beat — is what the simulation is then
    /// made to fly (<see cref="IWatchPlanner"/>).
    /// </summary>
    public sealed class WatchTicket
    {
        public WatchTicket(string manifestEntryId, FlightRecord record, string title, string cargo, string destinationName, string assetKey,
            double monthlyIncomeM = 0, string note = null, WatchOccasion occasion = WatchOccasion.FirstFlight, FlightAftermathView aftermath = null)
        {
            Aftermath = aftermath;
            // A flight with no go to give is not a first flight being flown: it is one seen again.
            Occasion = string.IsNullOrEmpty(manifestEntryId) && occasion == WatchOccasion.FirstFlight ? WatchOccasion.Replay : occasion;
            MonthlyIncomeM = monthlyIncomeM;
            Note = note ?? string.Empty;
            ManifestEntryId = manifestEntryId ?? string.Empty;
            Record = record ?? throw new ArgumentNullException(nameof(record));
            Title = title ?? string.Empty;
            Cargo = cargo ?? string.Empty;
            DestinationName = destinationName ?? string.Empty;
            AssetKey = assetKey ?? string.Empty;
        }

        /// <summary>"Wren B1 · Flight 1": a flight's title, in one place.</summary>
        public static string TitleOf(FlightRecord record) => record.DesignName + " B" + record.Block.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                                                             " · Flight " + record.Number.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>What the flight, lost, left the company with when it was booked (the result card's consequence); null when nobody read it (a replay).</summary>
        public FlightAftermathView Aftermath { get; }

        /// <summary>The Manifest entry whose go put the flight on the pad; empty for a flight shown from the books (the opening, a replay).</summary>
        public string ManifestEntryId { get; }

        /// <summary>What kind of watching this is (how it starts).</summary>
        public WatchOccasion Occasion { get; }


        /// <summary>The flight as the company records it.</summary>
        public FlightRecord Record { get; }

        /// <summary>"Wren B1 · Flight 1".</summary>
        public string Title { get; }

        /// <summary>What it carries, in words ("Relay-1").</summary>
        public string Cargo { get; }

        public string DestinationName { get; }

        /// <summary>The company's key for what the flight leaves in orbit (an own asset's id, or "flight-3"): the orbital records carry it in their kind.</summary>
        public string AssetKey { get; }

        /// <summary>What the cargo earns a month once it is up, $ M (the opening flight's own satellite); 0 for a delivery paid on the day.</summary>
        public double MonthlyIncomeM { get; }

        /// <summary>The scenario's line about the flight (the opening flight's); empty for none.</summary>
        public string Note { get; }

        /// <summary>True when a part fails on the way (the draw's failure is not a mere shortfall).</summary>
        public bool PartFails => Record.FailureKind == FlightFailureKind.FirstTimeItem || Record.FailureKind == FlightFailureKind.Routine;
    }

    /// <summary>How the spectator left a watched flight: what of it was seen, and the screen asked for next.</summary>
    public readonly struct WatchLeave
    {
        /// <summary>Left without the flight having been seen at all (it could not be shown, or a scripted run moved on): the Board comes back.</summary>
        public static WatchLeave Unseen => new WatchLeave(0, false, true, CompanyScreen.Board);

        public WatchLeave(double secondsWatched, bool sawLiftOff, bool leftEarly, CompanyScreen next)
        {
            SecondsWatched = secondsWatched;
            SawLiftOff = sawLiftOff;
            LeftEarly = leftEarly;
            Next = next;
        }

        /// <summary>Seconds the flight itself was on screen, from the count to the result (the wait on the pad is not watching).</summary>
        public double SecondsWatched { get; }

        public bool SawLiftOff { get; }

        /// <summary>Skipped to the result before the flight's own end.</summary>
        public bool LeftEarly { get; }

        /// <summary>The Board, or the design desk (a lost flight's card offers both).</summary>
        public CompanyScreen Next { get; }
    }

    /// <summary>
    /// The watched flight's vehicle (immutable): the block's sheet drawn into parts (<see cref="Drawn"/>), flown at the flight's payload
    /// (<see cref="AsDrawn"/>), and which catalogue part each of the design's own parts takes its art from.
    /// </summary>
    public sealed class WatchVehicle
    {
        public WatchVehicle(SheetVehicle drawn, FlightVehicle asDrawn, IReadOnlyDictionary<string, string> templates)
        {
            Drawn = drawn ?? throw new ArgumentNullException(nameof(drawn));
            AsDrawn = asDrawn ?? throw new ArgumentNullException(nameof(asDrawn));
            Templates = templates ?? throw new ArgumentNullException(nameof(templates));
        }

        public SheetVehicle Drawn { get; }

        /// <summary>The vehicle carrying the flight's payload, its engines as the catalogue has them.</summary>
        public FlightVehicle AsDrawn { get; }

        /// <summary>Part id → the catalogue part whose art it wears (sized parts, the payload's carrier, engine variants).</summary>
        public IReadOnlyDictionary<string, string> Templates { get; }
    }

    /// <summary>
    /// A watched flight ready to fly (immutable): the vehicle as this day flies it (its engines' day applied: <see cref="EngineFactor"/>),
    /// the proof's trimmed program, the propulsion lost on the way when the draw says a part fails, and <see cref="Record"/> — the same
    /// flight flown headlessly with exactly these inputs: the flight of record. What is watched is that flight flown again, step for
    /// step, in the scene; "skip to the result" takes the record as it is.
    /// </summary>
    public sealed class WatchPlan
    {
        public WatchPlan(FlightVehicle vehicle, AscentParameters program, PropulsionLossPlan loss, double engineFactor, AscentOutcome nominal, AscentOutcome record,
            bool agrees, int flights)
        {
            Vehicle = vehicle ?? throw new ArgumentNullException(nameof(vehicle));
            Program = program ?? throw new ArgumentNullException(nameof(program));
            Nominal = nominal ?? throw new ArgumentNullException(nameof(nominal));
            Record = record ?? throw new ArgumentNullException(nameof(record));
            Loss = loss;
            EngineFactor = engineFactor;
            Agrees = agrees;
            Flights = flights;
        }

        public FlightVehicle Vehicle { get; }
        public AscentParameters Program { get; }
        public PropulsionLossPlan Loss { get; }

        /// <summary>The day's factor on every engine's specific impulse (1 = as drawn).</summary>
        public double EngineFactor { get; }

        /// <summary>The same vehicle on a day when nothing varies (factor 1, nothing lost): where the timeline's beats come from.</summary>
        public AscentOutcome Nominal { get; }

        /// <summary>The flight of record: these inputs flown headlessly.</summary>
        public AscentOutcome Record { get; }

        /// <summary>True when the flight of record ends as the company's resolution says (orbit, or not).</summary>
        public bool Agrees { get; }

        /// <summary>Headless flights the plan took.</summary>
        public int Flights { get; }

        /// <summary>The speed the target orbit needs, m/s (the webcast's "of 7 560").</summary>
        public double TargetSpeed => Record.Facts.CircularSpeed(Program.TargetAltitude);
    }

    /// <summary>Where the watch desk stands with the flight it holds.</summary>
    public enum WatchStage
    {
        /// <summary>Nothing is being watched.</summary>
        None = 0,

        /// <summary>The rocket is on the pad; the proof whose program it flies is not in yet (a new company's starting rocket).</summary>
        AwaitingProof = 1,

        /// <summary>The day's flight is being worked out (a few headless flights).</summary>
        Planning = 2,

        /// <summary>Ready to fly: <see cref="IWatchDeskReader.Plan"/> is in.</summary>
        Ready = 3,
    }

    /// <summary>What kind of watching a ticket is for: how the flight starts and whether its end books anything.</summary>
    public enum WatchOccasion
    {
        /// <summary>A first flight given its go on the Board (and booked there): the count runs as soon as the day's flight is ready.</summary>
        FirstFlight = 0,

        /// <summary>A new company's opening flight: the pad at dawn, the founder's name, "Watch the launch" (UX §1.2).</summary>
        Opening = 1,

        /// <summary>A flight from the books seen again: the count runs as soon as it is ready; nothing is booked.</summary>
        Replay = 2,
    }
}
