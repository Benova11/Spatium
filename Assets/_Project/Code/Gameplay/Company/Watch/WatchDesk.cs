using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Spatium.Company.Commands;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Sheets;
using Spatium.Gameplay.Company.Flow;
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

        /// <summary>Why the flight cannot be shown (<see cref="WatchStage.Refused"/>), in plain words.</summary>
        string Problem { get; }
    }

    /// <summary>
    /// The company's side of a watched flight (S8 T6): takes a first flight's go to the pad instead of resolving it out of sight, has
    /// the day's flight planned, and — when it has been watched, or skipped — gives the go for real and writes what was left in orbit.
    /// </summary>
    public interface IWatchDesk : IWatchDeskReader
    {
        /// <summary>
        /// The go for a flight on the Manifest. A first flight goes to the pad (the Watch screen comes up; its result is booked by
        /// <see cref="Conclude"/>); any other flight flies now. The reasons when the rules refuse it; empty when accepted.
        /// </summary>
        IReadOnlyList<string> Go(string manifestEntryId);

        /// <summary>
        /// Puts a flight already in the company's books on the pad to be watched (the opening flight; a flight from the Record seen
        /// again): nothing is booked when it ends. False when another flight is on the desk or the parts cannot draw it.
        /// </summary>
        bool Show(WatchTicket ticket);

        /// <summary>True when the new company's opening flight has not been watched yet: it is put on the pad and the Watch screen comes up.</summary>
        bool OfferOpening();

        /// <summary>
        /// The flight is over (watched to its end, or skipped to its result — the same thing to the company): the go is given, the
        /// payload and the upper stage are written to the orbital registry when the flight of record reached its orbit, the year is
        /// saved and the Board comes back. Leaving before the day's flight is planned changes nothing for the company (its result never
        /// depended on the scene); the orbital records follow when the flight of record has been flown (<see cref="WatchStage.Filing"/>).
        /// </summary>
        void Conclude();
    }

    /// <summary>The company year as the watch desk uses it, as one dependency.</summary>
    public sealed class WatchCompanySide
    {
        public WatchCompanySide(ICompanyStateSource source, ICompanyCommandProcessor processor, ICompanyCommands commands, ScenarioDefinition scenario,
            ICompanyRevision revision, ICompanyAutosave autosave, IWatchCalendar calendar)
        {
            Calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            Source = source ?? throw new ArgumentNullException(nameof(source));
            Processor = processor ?? throw new ArgumentNullException(nameof(processor));
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
            Scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            Revision = revision ?? throw new ArgumentNullException(nameof(revision));
            Autosave = autosave ?? throw new ArgumentNullException(nameof(autosave));
        }

        public ICompanyStateSource Source { get; }
        public ICompanyCommandProcessor Processor { get; }
        public ICompanyCommands Commands { get; }
        public ScenarioDefinition Scenario { get; }
        public ICompanyRevision Revision { get; }
        public ICompanyAutosave Autosave { get; }
        public IWatchCalendar Calendar { get; }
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

    /// <summary>The flight side as the watch desk uses it, as one dependency.</summary>
    public sealed class WatchFlightSide
    {
        public WatchFlightSide(ISheetMapper mapper, ISheetDesigns designs, IProofFingerprint fingerprint, IWatchPlanner planner, WatchArt art)
        {
            Mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            Designs = designs ?? throw new ArgumentNullException(nameof(designs));
            Fingerprint = fingerprint ?? throw new ArgumentNullException(nameof(fingerprint));
            Planner = planner ?? throw new ArgumentNullException(nameof(planner));
            Art = art ?? throw new ArgumentNullException(nameof(art));
        }

        public ISheetMapper Mapper { get; }
        public ISheetDesigns Designs { get; }
        public IProofFingerprint Fingerprint { get; }
        public IWatchPlanner Planner { get; }
        public WatchArt Art { get; }
    }

    /// <summary>
    /// Writes what a flight left in orbit to the registry (ADR-0025: light records): the payload and the spent upper stage, both on the
    /// orbit the flight of record ended on (<see cref="IAssetRecorder.TryFromAscent(OrbitalAssetId, string, Spatium.Core.Proving.AscentOutcome, out OrbitalAssetRecord)"/>).
    /// The company's key rides in the record's kind ("satellite:relay-1", "upper-stage:relay-1") — the registry keeps no names.
    /// </summary>
    public interface IWatchAssetLog
    {
        /// <summary>True when the records for <paramref name="assetKey"/> are already held.</summary>
        bool Holds(string assetKey);

        /// <summary>
        /// Adds the two records; false when the flight left nothing in orbit. The flight of record was flown in a headless world of its
        /// own clock: its end is turned about the body's axis to the launch it stands for — the program engaged at
        /// <paramref name="engagedAt"/> (simulation time, s) — so the orbit's plane and the record's epoch are the company's day's.
        /// </summary>
        bool Write(string assetKey, Spatium.Core.Proving.AscentOutcome flight, double engagedAt);
    }

    public sealed class WatchAssetLog : IWatchAssetLog
    {
        public const string SatelliteKind = "satellite", UpperStageKind = "upper-stage";

        readonly IOrbitalAssetRegistry _registry;
        readonly IAssetRecorder _recorder;
        readonly Spatium.Core.Bodies.IBodyFrames _frames;

        public WatchAssetLog(IOrbitalAssetRegistry registry, IAssetRecorder recorder, Spatium.Core.Bodies.IBodyFrames frames)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));
            _frames = frames ?? throw new ArgumentNullException(nameof(frames));
        }

        /// <summary>"satellite:relay-1".</summary>
        public static string Kind(string kind, string assetKey) => kind + ":" + assetKey;

        public bool Holds(string assetKey)
        {
            string kind = Kind(SatelliteKind, assetKey);
            IReadOnlyList<OrbitalAssetRecord> records = _registry.Records;
            for (int i = 0; i < records.Count; i++)
            {
                if (string.Equals(records[i].Kind, kind, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public bool Write(string assetKey, Spatium.Core.Proving.AscentOutcome flight, double engagedAt)
        {
            if (flight == null || !flight.ReachedOrbit || !flight.End.Known || Holds(assetKey))
            {
                return false;
            }

            // The record's own clock: its program engaged the lift-off delay and the flight time before its end.
            Spatium.Core.Proving.AscentEndState end = flight.End;
            double delay = double.IsNaN(flight.Timeline.LiftOffDelay) ? 0 : flight.Timeline.LiftOffDelay;
            double recordEngaged = end.Time - flight.FlightTime - delay;
            double time = engagedAt + (end.Time - recordEngaged);
            // Gravity and air do not care which way the Earth faces: the same flight from the same pad at another hour is this one turned
            // with the body, from where its axes stood at the record's end to where they stand at the launch's.
            Spatium.Core.Math.QuaternionD turn = _frames.BodyFixedToInertial(end.Body, time) * _frames.BodyFixedToInertial(end.Body, end.Time).Inverse;
            var state = new Spatium.Core.Orbits.StateVector(turn.Rotate(end.State.Position), turn.Rotate(end.State.Velocity));
            OrbitalAssetId first = _registry.Reserve(2);
            _registry.Add(_recorder.FromState(first, Kind(SatelliteKind, assetKey), end.Body, state, time));
            _registry.Add(_recorder.FromState(first.Offset(1), Kind(UpperStageKind, assetKey), end.Body, state, time));
            return true;
        }
    }

    /// <inheritdoc cref="IWatchDesk"/>
    /// <remarks>
    /// The flight's outcome is the company's outcome by construction: the record watched is the go command applied to a copy of the year
    /// (<see cref="ICompanyCommandProcessor"/> is pure), and <see cref="Conclude"/> applies that same command to the year itself — so
    /// the year after a watched flight is, bit for bit, the year after the same flight resolved unwatched. The plan is made off the
    /// main thread and taken up in <see cref="Tick"/>.
    /// </remarks>
    public sealed class WatchDesk : IWatchDesk, ITickable, IDisposable
    {
        readonly WatchCompanySide _company;
        readonly WatchFlightSide _flight;
        readonly IWatchAssetLog _assets;
        readonly ICompanyFlow _flow;
        readonly ILogService _log;
        CancellationTokenSource _cancel;
        Task<WatchPlan> _planning;
        int _revision = -1;
        WatchStage _stage;
        bool _filing;

        public WatchDesk(WatchCompanySide company, WatchFlightSide flight, IWatchAssetLog assets, ICompanyFlow flow, ILogService log)
        {
            _company = company ?? throw new ArgumentNullException(nameof(company));
            _flight = flight ?? throw new ArgumentNullException(nameof(flight));
            _assets = assets ?? throw new ArgumentNullException(nameof(assets));
            _flow = flow ?? throw new ArgumentNullException(nameof(flow));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public WatchStage Stage => _filing && _stage != WatchStage.None ? WatchStage.Filing : _stage;
        public WatchTicket Ticket { get; private set; }
        public WatchVehicle Vehicle { get; private set; }
        public WatchPlan Plan { get; private set; }
        public string Problem { get; private set; } = string.Empty;

        public IReadOnlyList<string> Go(string manifestEntryId)
        {
            var go = new GoForLaunch(manifestEntryId);
            CompanyState now = _company.Source.Current;
            // The go on a copy of the year: the record it books is the flight to watch.
            CommandResult preview = _company.Processor.Apply(now, go);
            if (!preview.Accepted)
            {
                return preview.Reasons;
            }

            FlightRecord record = preview.State.Flights.Count > now.Flights.Count ? preview.State.Flights[preview.State.Flights.Count - 1] : null;
            if (record == null || !record.First || Stage != WatchStage.None)
            {
                return _company.Commands.Do(go).Reasons;
            }

            if (!Hold(new WatchTicket(manifestEntryId, record, Title(record), Cargo(record), _company.Scenario.Destination(record.DestinationId).Name,
                    "flight-" + record.Number.ToString(CultureInfo.InvariantCulture))))
            {
                // The parts cannot draw it (they drew it for its proof: this is a fault, not a rule): the flight resolves unwatched.
                _log.Warning(nameof(WatchDesk), $"Flight {record.Number} cannot be shown ({Problem}); it resolves without a scene.");
                Clear();
                return _company.Commands.Do(go).Reasons;
            }

            _flow.Go(CompanyScreen.Watch);
            return Array.Empty<string>();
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

            // Watched once: its satellite is in the registry (a year taken up from a save comes back to the Board).
            if (record == null || !record.Succeeded || _assets.Holds(opening.AssetId))
            {
                return false;
            }

            return Show(new WatchTicket(string.Empty, record, Title(record), opening.AssetName, _company.Scenario.Destination(record.DestinationId).Name, opening.AssetId,
                opening.TrialIncomeMPerMonth, opening.Description, WatchOccasion.Opening));
        }

        public bool Show(WatchTicket ticket)
        {
            if (ticket == null) throw new ArgumentNullException(nameof(ticket));
            if (Stage != WatchStage.None || !ticket.Booked)
            {
                return false;
            }

            if (!Hold(ticket))
            {
                _log.Warning(nameof(WatchDesk), $"{ticket.Title} cannot be shown ({Problem}).");
                Clear();
                return false;
            }

            _flow.Go(CompanyScreen.Watch);
            return true;
        }

        public void Conclude()
        {
            if (_filing || (_stage != WatchStage.Ready && _stage != WatchStage.AwaitingProof && _stage != WatchStage.Planning))
            {
                return;
            }

            WatchTicket ticket = Ticket;
            if (!ticket.Booked)
            {
                CommandResult result = _company.Commands.Do(new GoForLaunch(ticket.ManifestEntryId));
                if (!result.Accepted)
                {
                    _log.Error(nameof(WatchDesk), "The watched flight's go was refused: " + string.Join(" ", result.Reasons));
                }
            }

            if (_stage == WatchStage.Ready)
            {
                File(ticket, Plan);
                Clear();
            }
            else
            {
                // The flight of record is not flown yet: the desk keeps the ticket until it is, then files what it left in orbit.
                _filing = true;
            }

            _flow.Go(CompanyScreen.Board);
        }

        /// <summary>What the flight left in orbit goes into the registry (and the year is saved with it).</summary>
        void File(WatchTicket ticket, WatchPlan plan)
        {
            if (!plan.Agrees)
            {
                _log.Error(nameof(WatchDesk), $"{ticket.Title}: the flight of record ({plan.Record}) does not end as the company's resolution says " +
                    $"(succeeded: {ticket.Record.Succeeded}).");
            }

            if (ticket.Record.Succeeded && _assets.Write(ticket.AssetKey, plan.Record, _company.Calendar.EngageTime(ticket.Record.DayOfYear)))
            {
                _company.Autosave.Request();
            }
        }

        public void Tick()
        {
            if (_stage == WatchStage.AwaitingProof && _company.Revision.Revision != _revision)
            {
                _revision = _company.Revision.Revision;
                StartPlanning();
            }

            if (_stage != WatchStage.Planning || _planning == null || !_planning.IsCompleted)
            {
                return;
            }

            Task<WatchPlan> planned = _planning;
            _planning = null;
            if (planned.Status == TaskStatus.RanToCompletion)
            {
                Plan = planned.Result;
                _stage = WatchStage.Ready;
                if (_filing)
                {
                    File(Ticket, Plan);
                    Clear();
                    return;
                }

                _log.Info(nameof(WatchDesk), $"{Ticket.Title}: the day's flight is ready after {Plan.Flights} headless flights — engines ×{Plan.EngineFactor:F4}, " +
                    $"record: {Plan.Record}; the company says {(Ticket.Record.Succeeded ? "delivered" : "lost")} with {Ticket.Record.ActualSpeedToSpareMs:F0} m/s to spare.");
            }
            else if (!planned.IsCanceled)
            {
                Problem = planned.Exception?.GetBaseException().Message ?? "the flight could not be planned";
                _stage = WatchStage.Refused;
                _log.Error(nameof(WatchDesk), "Planning the watched flight failed: " + Problem);
            }
        }

        public void Dispose() => Clear();

        /// <summary>Takes the flight: its vehicle is drawn now (the pad can show it); its plan follows when its proof is in.</summary>
        bool Hold(WatchTicket ticket)
        {
            FlightSheet sheet = _flight.Mapper.ToFlight(ticket.Record.Sheet);
            if (!_flight.Designs.TryDraw(sheet, out SheetVehicle drawn, out string problem))
            {
                Problem = problem ?? string.Empty;
                return false;
            }

            var templates = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> variant in _flight.Art.VariantTemplates)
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

            Ticket = ticket;
            Vehicle = new WatchVehicle(drawn, drawn.At(ticket.Record.PayloadKg), templates);
            Plan = null;
            Problem = string.Empty;
            _stage = WatchStage.AwaitingProof;
            _revision = -1;
            return true;
        }

        void StartPlanning()
        {
            FlightSheet sheet = _flight.Mapper.ToFlight(Ticket.Record.Sheet);
            DesignProof proof = _company.Source.Current.Proof(_flight.Fingerprint.Of(sheet, Ticket.Record.DestinationId), Ticket.Record.DestinationId);
            if (proof == null || proof.Status != ProofStatus.Proven)
            {
                // Not in yet (the pad waits with the rehearsals shown), or refused — then the company would not have flown it.
                return;
            }

            _cancel = new CancellationTokenSource();
            _planning = _flight.Planner.Plan(Ticket, Vehicle, proof.Program, _cancel.Token);
            _stage = WatchStage.Planning;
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
            _stage = WatchStage.None;
            _filing = false;
        }

        static string Title(FlightRecord record) =>
            record.DesignName + " B" + record.Block.ToString(CultureInfo.InvariantCulture) + " · Flight " + record.Number.ToString(CultureInfo.InvariantCulture);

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
