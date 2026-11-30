using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Spatium.Company.Commands;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Core.Sheets;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Playtest;
using Spatium.Gameplay.Company.Proving;
using Spatium.Gameplay.Company.Session;
using Spatium.Services.Diagnostics;
using VContainer.Unity;

namespace Spatium.Gameplay.Company.Watch
{
    /// <summary>What the watched flight's scene and screens read of the desk: the flight held, its vehicle, its plan once ready.</summary>
    public interface IWatchDeskReader
    {
        WatchStage Stage { get; }

        /// <summary>The flight held; null when <see cref="Stage"/> is <see cref="WatchStage.None"/>.</summary>
        WatchTicket Ticket { get; }

        WatchVehicle Vehicle { get; }

        /// <summary>The flight ready to fly; null until <see cref="WatchStage.Ready"/>.</summary>
        WatchPlan Plan { get; }
    }

    /// <summary>
    /// The company's side of a watched flight (S8 T6): gives a flight its go — booked at once, like any go — and takes a first flight to
    /// the pad to be watched, has the day's flight planned, and when it has been watched, or skipped, notes that in the year and has
    /// what it left in orbit filed.
    /// </summary>
    public interface IWatchDesk : IWatchDeskReader
    {
        /// <summary>
        /// The go for a flight on the Manifest: the command is applied now, whatever follows (gate-4 B-2: the record watched is the
        /// record booked, and nothing that lands while it is watched can change it). A first flight then goes to the pad — the Watch
        /// screen comes up, and the Board with the result behind it; any other flight has simply flown. The reasons when the rules
        /// refuse the go; empty when it was given. <paramref name="via"/> says where the go was given (the playtest log's).
        /// </summary>
        IReadOnlyList<string> Go(string manifestEntryId, FlightOfferVia via);

        /// <summary>
        /// Puts a flight from the company's books on the pad to be watched (the opening flight; a flight from the Record seen again).
        /// False when another flight is on the pad or the parts cannot draw it.
        /// </summary>
        bool Show(WatchTicket ticket);

        /// <summary>True when the new company's opening flight has not been watched yet: it is put on the pad and the Watch screen comes up.</summary>
        bool OfferOpening();

        /// <summary>
        /// The flight is over for the spectator (watched to its end, or skipped to its result — the same thing to the company, at any
        /// point): the year notes it was watched (<see cref="MarkFlightWatched"/>), what it left in orbit is filed — now, when its
        /// flight of record is flown; off-screen when it is not (<see cref="IWatchFiling"/>) — and the Board comes back, or the screen
        /// <paramref name="leave"/> asks for.
        /// </summary>
        void Conclude(WatchLeave leave);
    }

    /// <summary>The company year as the watch desk uses it, as one dependency.</summary>
    public sealed class WatchCompanySide
    {
        public WatchCompanySide(ICompanyStateSource source, ICompanyCommands commands, ScenarioDefinition scenario, ICompanyRevision revision, IWatchCalendar calendar,
            IFlightAftermathReader aftermath)
        {
            Aftermath = aftermath ?? throw new ArgumentNullException(nameof(aftermath));
            Source = source ?? throw new ArgumentNullException(nameof(source));
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
            Scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            Revision = revision ?? throw new ArgumentNullException(nameof(revision));
            Calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public ICompanyStateSource Source { get; }
        public ICompanyCommands Commands { get; }
        public ScenarioDefinition Scenario { get; }
        public ICompanyRevision Revision { get; }
        public IWatchCalendar Calendar { get; }
        public IFlightAftermathReader Aftermath { get; }
    }

    /// <summary>What the watch desk reports to the playtest log, as one dependency: first flights offered and watched, and the desk reached from a result card.</summary>
    public sealed class WatchDeskFacts
    {
        public WatchDeskFacts(IFlightWatchFacts flights, IDeskFacts desk)
        {
            Flights = flights ?? throw new ArgumentNullException(nameof(flights));
            Desk = desk ?? throw new ArgumentNullException(nameof(desk));
        }

        public IFlightWatchFacts Flights { get; }
        public IDeskFacts Desk { get; }
    }

    /// <summary>
    /// Which catalogue part an engine variant takes its art from (a scenario's invented engine has none of its own): variant part id →
    /// base part id. Filled by the composition root from the scenario's flight-side table.
    /// </summary>
    public sealed class WatchArt
    {
        public WatchArt(IReadOnlyDictionary<string, string> variantTemplates)
        {
            VariantTemplates = variantTemplates ?? throw new ArgumentNullException(nameof(variantTemplates));
        }

        public IReadOnlyDictionary<string, string> VariantTemplates { get; }
    }

    /// <summary>The flight side as the watch desk uses it, as one dependency: a flight's record drawn into its vehicle, its proof's key, the planner.</summary>
    public sealed class WatchFlightSide
    {
        readonly ISheetMapper _mapper;
        readonly ISheetDesigns _designs;
        readonly IProofFingerprint _fingerprint;
        readonly WatchArt _art;

        public WatchFlightSide(ISheetMapper mapper, ISheetDesigns designs, IProofFingerprint fingerprint, IWatchPlanner planner, WatchArt art)
        {
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _designs = designs ?? throw new ArgumentNullException(nameof(designs));
            _fingerprint = fingerprint ?? throw new ArgumentNullException(nameof(fingerprint));
            Planner = planner ?? throw new ArgumentNullException(nameof(planner));
            _art = art ?? throw new ArgumentNullException(nameof(art));
        }

        public IWatchPlanner Planner { get; }

        /// <summary>The fingerprint of the proof whose program the flight flies (its sheet to its destination).</summary>
        public string FingerprintOf(FlightRecord record) => _fingerprint.Of(_mapper.ToFlight(record.Sheet), record.DestinationId);

        /// <summary>The flight's vehicle: its sheet drawn into parts, carrying its payload, each part with the art it wears. False, with why, when the parts cannot draw it.</summary>
        public bool TryDraw(FlightRecord record, out WatchVehicle vehicle, out string problem)
        {
            if (!_designs.TryDraw(_mapper.ToFlight(record.Sheet), out SheetVehicle drawn, out problem))
            {
                problem = problem ?? string.Empty;
                vehicle = null;
                return false;
            }

            var templates = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> variant in _art.VariantTemplates)
            {
                templates[variant.Key] = variant.Value;
            }

            foreach (SheetStructureEntry entry in drawn.Structure)
            {
                if (!entry.IsStock)
                {
                    templates[entry.Part.Id] = entry.TemplateId;
                }
            }

            vehicle = new WatchVehicle(drawn, drawn.At(record.PayloadKg), templates);
            problem = string.Empty;
            return true;
        }
    }

    /// <inheritdoc cref="IWatchDesk"/>
    /// <remarks>
    /// The flight's outcome is the company's outcome by construction: the go is an ordinary command, applied when it is given, and the
    /// flight watched is the record it booked — so the year after a watched flight is the year after the same go unwatched, plus the
    /// two notes that it was watched and filed. The plan is made off the main thread and taken up in <see cref="Tick"/>; a flight that
    /// cannot be planned is concluded there and then (gate-4 B-1: its result stands, and the spectator is not left on an empty pad).
    /// </remarks>
    public sealed class WatchDesk : IWatchDesk, ITickable, IDisposable
    {
        readonly WatchCompanySide _company;
        readonly WatchFlightSide _flight;
        readonly IWatchFiling _filing;
        readonly ICompanyFlow _flow;
        readonly ILogService _log;
        readonly WatchDeskFacts _facts;
        CancellationTokenSource _cancel;
        Task<WatchPlan> _planning;
        int _revision = -1;

        public WatchDesk(WatchCompanySide company, WatchFlightSide flight, IWatchFiling filing, ICompanyFlow flow, ILogService log, WatchDeskFacts facts)
        {
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _company = company ?? throw new ArgumentNullException(nameof(company));
            _flight = flight ?? throw new ArgumentNullException(nameof(flight));
            _filing = filing ?? throw new ArgumentNullException(nameof(filing));
            _flow = flow ?? throw new ArgumentNullException(nameof(flow));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public WatchStage Stage { get; private set; }
        public WatchTicket Ticket { get; private set; }
        public WatchVehicle Vehicle { get; private set; }
        public WatchPlan Plan { get; private set; }

        public IReadOnlyList<string> Go(string manifestEntryId, FlightOfferVia via)
        {
            int flown = _company.Source.Current.Flights.Count;
            CommandResult go = _company.Commands.Do(new GoForLaunch(manifestEntryId));
            if (!go.Accepted)
            {
                return go.Reasons;
            }

            CompanyState now = _company.Source.Current;
            FlightRecord record = now.Flights.Count > flown ? now.Flights[now.Flights.Count - 1] : null;
            if (record == null || !record.First || Stage != WatchStage.None)
            {
                // Not a first flight, or the pad is taken: it has flown unseen (a first flight's orbital records are filed off-screen).
                return Array.Empty<string>();
            }

            var ticket = new WatchTicket(manifestEntryId, record, WatchTicket.TitleOf(record), Cargo(record), _company.Scenario.Destination(record.DestinationId).Name,
                WatchAssetLog.KeyOf(record), aftermath: _company.Aftermath.After(record.Number));
            if (!Hold(ticket, out string problem))
            {
                // The parts cannot draw it (they drew it for its proof: this is a fault, not a rule): its result stands without a scene.
                _log.Warning(nameof(WatchDesk), $"Flight {record.Number} cannot be shown ({problem}); it has flown without a scene.");
                return Array.Empty<string>();
            }

            _facts.Flights.Offered(record.Number, FirstIndex(now, record), via);
            _flow.Go(CompanyScreen.Watch);
            return Array.Empty<string>();
        }

        /// <summary>Which of the year's first flights this is, the opening flight being 1.</summary>
        static int FirstIndex(CompanyState state, FlightRecord record)
        {
            int index = 0;
            foreach (FlightRecord flown in state.Flights)
            {
                if (flown.Number <= record.Number && (flown.First || flown.Origin == FlightOrigin.Opening))
                {
                    index++;
                }
            }

            return index;
        }

        public bool OfferOpening()
        {
            CompanyState state = _company.Source.Current;
            if (Stage != WatchStage.None || state == null || _company.Scenario.OpeningFlights.Count == 0)
            {
                return false;
            }

            OpeningFlightDefinition opening = _company.Scenario.OpeningFlights[0];
            FlightRecord record = null;
            foreach (FlightRecord flown in state.Flights)
            {
                if (flown.Origin == FlightOrigin.Opening && flown.OwnAssetId == opening.AssetId)
                {
                    record = flown;
                }
            }

            // Watched once is in the year itself (gate-4 B-3): a year taken up from a save after that comes back to the Board.
            if (record == null || !record.Succeeded || record.Watched)
            {
                return false;
            }

            if (Show(new WatchTicket(string.Empty, record, WatchTicket.TitleOf(record), opening.AssetName, _company.Scenario.Destination(record.DestinationId).Name,
                    WatchAssetLog.KeyOf(record), opening.TrialIncomeMPerMonth, opening.Description, WatchOccasion.Opening)))
            {
                _facts.Flights.Offered(record.Number, FirstIndex(state, record), FlightOfferVia.Start);
                return true;
            }

            // It cannot be drawn, and will not be the next time either: not offered again, and filed off-screen like any flight unseen.
            MarkWatched(record.Number);
            return false;
        }

        public bool Show(WatchTicket ticket)
        {
            if (ticket == null) throw new ArgumentNullException(nameof(ticket));
            if (Stage != WatchStage.None)
            {
                return false;
            }

            if (!Hold(ticket, out string problem))
            {
                _log.Warning(nameof(WatchDesk), $"{ticket.Title} cannot be shown ({problem}).");
                return false;
            }

            _flow.Go(CompanyScreen.Watch);
            return true;
        }

        public void Conclude(WatchLeave leave)
        {
            if (Stage == WatchStage.None)
            {
                return;
            }

            WatchTicket ticket = Ticket;
            if (ticket.Occasion != WatchOccasion.Replay)
            {
                _facts.Flights.Watched(ticket.Record.Number, leave.SecondsWatched, leave.SawLiftOff, leave.LeftEarly);
            }

            WatchPlan plan = Stage == WatchStage.Ready ? Plan : null;
            // The pad is free before anything else is asked of the year (the filing below looks at who holds it).
            Clear();
            MarkWatched(ticket.Record.Number);
            if (plan != null)
            {
                _filing.File(ticket.Record, plan);
            }

            // Otherwise the flight of record is not flown yet: the year still owes the flight's records, and the filing takes it up.
            if (leave.Next == CompanyScreen.Design)
            {
                _facts.Desk.OpeningVia(DeskVia.ResultCard);
                _flow.Go(CompanyScreen.Design);
                return;
            }

            _flow.Go(CompanyScreen.Board);
        }

        public void Tick()
        {
            if (Stage == WatchStage.AwaitingProof && _company.Revision.Revision != _revision)
            {
                _revision = _company.Revision.Revision;
                StartPlanning();
            }

            if (Stage == WatchStage.Planning && _planning != null && _planning.IsCompleted)
            {
                Task<WatchPlan> planned = _planning;
                _planning = null;
                if (planned.Status == TaskStatus.RanToCompletion)
                {
                    Plan = planned.Result;
                    Stage = WatchStage.Ready;
                    _log.Info(nameof(WatchDesk), $"{Ticket.Title}: the day's flight is ready after {Plan.Flights} headless flights — engines ×{Plan.EngineFactor:F4}, " +
                        $"record: {Plan.Record}; the company says {(Ticket.Record.Succeeded ? "delivered" : "lost")} with {Ticket.Record.ActualSpeedToSpareMs:F0} m/s to spare.");
                }
                else if (!planned.IsCanceled)
                {
                    Refuse(planned.Exception?.GetBaseException().Message ?? "the flight could not be planned");
                }
            }

            _filing.Tick(Ticket != null ? Ticket.Record.Number : 0, Stage == WatchStage.Planning);
        }

        public void Dispose() => Clear();

        /// <summary>Takes the flight: its vehicle is drawn now (the pad can show it); its plan follows when its proof is in.</summary>
        bool Hold(WatchTicket ticket, out string problem)
        {
            if (!_flight.TryDraw(ticket.Record, out WatchVehicle vehicle, out problem))
            {
                return false;
            }

            Ticket = ticket;
            Vehicle = vehicle;
            Plan = null;
            Stage = WatchStage.AwaitingProof;
            _revision = -1;
            return true;
        }

        void StartPlanning()
        {
            DesignProof proof = _company.Source.Current.Proof(_flight.FingerprintOf(Ticket.Record), Ticket.Record.DestinationId);
            if (proof == null || proof.Status == ProofStatus.Provisional)
            {
                // Not in yet: the pad waits with the rehearsals shown.
                return;
            }

            if (proof.Status != ProofStatus.Proven)
            {
                Refuse("its proof gave no program to fly it with");
                return;
            }

            _cancel = new CancellationTokenSource();
            _planning = _flight.Planner.Plan(Ticket, Vehicle, proof.Program, _cancel.Token);
            Stage = WatchStage.Planning;
        }

        /// <summary>
        /// The flight cannot be shown after all (gate-4 B-1): it is concluded as if skipped — its result is in the books since its go —
        /// and the Board comes back. What it left in orbit is the filing's to settle.
        /// </summary>
        void Refuse(string problem)
        {
            _log.Error(nameof(WatchDesk), $"{Ticket.Title} cannot be shown ({problem}); its result stands and the Board comes back.");
            Conclude(WatchLeave.Unseen);
        }

        void MarkWatched(int number)
        {
            FlightRecord booked = _company.Source.Current.FlightOrNull(number);
            if (booked != null && !booked.Watched)
            {
                _company.Commands.Do(new MarkFlightWatched(number));
            }
        }

        void Clear()
        {
            if (_cancel != null)
            {
                _cancel.Cancel();
                _cancel.Dispose();
                _cancel = null;
            }

            _planning = null;
            Ticket = null;
            Vehicle = null;
            Plan = null;
            Stage = WatchStage.None;
        }

        string Cargo(FlightRecord record)
        {
            var names = new List<string>();
            foreach (string job in record.JobIds)
            {
                names.Add(_company.Scenario.Job(job).Name);
            }

            if (record.OwnSatellites > 0)
            {
                names.Add(record.OwnSatellites.ToString(CultureInfo.InvariantCulture) + " of our own satellites");
            }

            if (record.MarketCargoKg > 0)
            {
                names.Add("market cargo");
            }

            return names.Count > 0 ? string.Join(" + ", names) : "a test payload";
        }
    }
}
