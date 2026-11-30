using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Spatium.Company.Commands;
using Spatium.Company.Rules;
using Spatium.Company.State;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Proving;
using Spatium.Services.Diagnostics;

namespace Spatium.Gameplay.Company.Watch
{
    /// <summary>
    /// Writes what a flight left in orbit to the registry (ADR-0025: light records): the payload and the spent upper stage, both on the
    /// orbit the flight of record ended on. The company's key rides in the record's kind ("satellite:relay-1", "upper-stage:relay-1") —
    /// the registry keeps no names.
    /// </summary>
    public interface IWatchAssetLog
    {
        /// <summary>True when the records for <paramref name="assetKey"/> are already held.</summary>
        bool Holds(string assetKey);

        /// <summary>
        /// Adds the two records; false when the flight left nothing in orbit or they are held already. The flight of record was flown in
        /// a headless world of its own clock: it is recorded as the launch it stands for, lifting off at <paramref name="liftOffAt"/>
        /// (simulation time, s) — <see cref="IAssetRecorder.TryFromAscent(OrbitalAssetId, string, AscentOutcome, double, out OrbitalAssetRecord)"/> —
        /// so the orbit's plane and the record's epoch are the company's day's.
        /// </summary>
        bool Write(string assetKey, AscentOutcome flight, double liftOffAt);
    }

    public sealed class WatchAssetLog : IWatchAssetLog
    {
        public const string SatelliteKind = "satellite", UpperStageKind = "upper-stage";

        readonly IOrbitalAssetRegistry _registry;
        readonly IAssetRecorder _recorder;

        public WatchAssetLog(IOrbitalAssetRegistry registry, IAssetRecorder recorder)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));
        }

        /// <summary>"satellite:relay-1".</summary>
        public static string Kind(string kind, string assetKey) => kind + ":" + assetKey;

        /// <summary>
        /// The company's key for what a flight leaves in orbit, in one place: the opening flight's own satellite by its id ("relay-1"),
        /// any other flight by its number ("flight-3").
        /// </summary>
        public static string KeyOf(FlightRecord record) => record.Origin == FlightOrigin.Opening && record.OwnAssetId.Length > 0
            ? record.OwnAssetId
            : "flight-" + record.Number.ToString(CultureInfo.InvariantCulture);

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

        public bool Write(string assetKey, AscentOutcome flight, double liftOffAt)
        {
            if (flight == null || !flight.ReachedOrbit || !flight.End.Known || Holds(assetKey))
            {
                return false;
            }

            OrbitalAssetId first = _registry.Reserve(2);
            _recorder.TryFromAscent(first, Kind(SatelliteKind, assetKey), flight, liftOffAt, out OrbitalAssetRecord satellite);
            _recorder.TryFromAscent(first.Offset(1), Kind(UpperStageKind, assetKey), flight, liftOffAt, out OrbitalAssetRecord stage);
            _registry.Add(satellite);
            _registry.Add(stage);
            return true;
        }
    }

    /// <summary>
    /// Settles what the company's watched flights left in orbit (S8 T6; gate-4 B-3). Which flights still owe their records is read from
    /// the year itself — a first flight, or the opening flight once it was watched, that succeeded and is not yet marked filed
    /// (<see cref="MarkFlightFiled"/>) — never from what the registry happens to hold, so a flight skipped before its plan was in, one
    /// that could not be shown, and one whose session ended early are all filed the next time the year is up.
    /// </summary>
    public interface IWatchFiling
    {
        /// <summary>
        /// Files a flight whose flight of record is already flown (it was watched to its plan): its records are written when it reached
        /// orbit, and the flight is marked filed either way.
        /// </summary>
        void File(FlightRecord record, WatchPlan plan);

        /// <summary>
        /// A frame: takes up the next flight that owes its records, has its flight of record flown off the main thread, and files it. The
        /// flight on the pad (<paramref name="onPad"/>, its number; 0 for none) is the pad's to file; nothing is started while the pad's
        /// own plan is being flown (<paramref name="padBusy"/>: one plan at a time). A flight whose proof is not in yet waits for it
        /// without holding up the others; one that cannot be flown at all is marked filed with nothing written, and logged.
        /// </summary>
        void Tick(int onPad, bool padBusy);
    }

    public sealed class WatchFiling : IWatchFiling, IDisposable
    {
        readonly WatchCompanySide _company;
        readonly WatchFlightSide _flight;
        readonly IWatchAssetLog _assets;
        readonly ILogService _log;
        CancellationTokenSource _cancel;
        Task<WatchPlan> _planning;
        int _number, _revision = -1, _onPad = -1;

        public WatchFiling(WatchCompanySide company, WatchFlightSide flight, IWatchAssetLog assets, ILogService log)
        {
            _company = company ?? throw new ArgumentNullException(nameof(company));
            _flight = flight ?? throw new ArgumentNullException(nameof(flight));
            _assets = assets ?? throw new ArgumentNullException(nameof(assets));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>True when the year still owes this flight's orbital records.</summary>
        static bool Owes(FlightRecord record) =>
            record.Succeeded && !record.Filed && (record.Origin == FlightOrigin.Opening ? record.Watched : record.First);

        public void File(FlightRecord record, WatchPlan plan)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            // The year's own record, as it stands now: the ticket's copy does not know what was marked since.
            FlightRecord booked = _company.Source.Current.FlightOrNull(record.Number);
            if (booked == null || booked.Filed)
            {
                return;
            }

            string title = WatchTicket.TitleOf(booked);
            if (!plan.Agrees)
            {
                _log.Error(nameof(WatchFiling), $"{title}: the flight of record ({plan.Record}) does not end as the company's resolution says " +
                    $"(succeeded: {booked.Succeeded}).");
            }

            if (booked.Succeeded && _assets.Write(WatchAssetLog.KeyOf(booked), plan.Record, _company.Calendar.LiftOffTime(booked.DayOfYear)))
            {
                _log.Info(nameof(WatchFiling), $"{title}: its payload and upper stage are in the orbital registry.");
            }

            Settle(booked.Number);
        }

        public void Tick(int onPad, bool padBusy)
        {
            CompanyState state = _company.Source.Current;
            if (state == null)
            {
                return;
            }

            if (_planning != null)
            {
                if (_planning.IsCompleted)
                {
                    TakeUp(state);
                }

                return;
            }

            // Looked at again only when the year moved or the pad changed hands: never every frame.
            if (padBusy || (_company.Revision.Revision == _revision && onPad == _onPad))
            {
                return;
            }

            _revision = _company.Revision.Revision;
            _onPad = onPad;
            foreach (FlightRecord record in state.Flights)
            {
                if (Owes(record) && record.Number != onPad && Start(state, record))
                {
                    return;
                }
            }
        }

        /// <returns>True when the flight was taken up or settled; false when it waits for its proof (the next owed flight is looked at).</returns>
        bool Start(CompanyState state, FlightRecord record)
        {
            DesignProof proof = state.Proof(_flight.FingerprintOf(record), record.DestinationId);
            if (proof == null || proof.Status == ProofStatus.Provisional)
            {
                return false;
            }

            string title = WatchTicket.TitleOf(record);
            if (proof.Status != ProofStatus.Proven)
            {
                _log.Error(nameof(WatchFiling), $"{title} has no proven program to fly its record with: nothing is written to the orbital registry.");
                Settle(record.Number);
                return true;
            }

            if (!_flight.TryDraw(record, out WatchVehicle vehicle, out string problem))
            {
                _log.Error(nameof(WatchFiling), $"{title} cannot be drawn ({problem}): nothing is written to the orbital registry.");
                Settle(record.Number);
                return true;
            }

            _number = record.Number;
            _cancel = new CancellationTokenSource();
            _planning = _flight.Planner.Plan(new WatchTicket(string.Empty, record, title, string.Empty, string.Empty, WatchAssetLog.KeyOf(record)), vehicle, proof.Program,
                _cancel.Token);
            return true;
        }

        void TakeUp(CompanyState state)
        {
            Task<WatchPlan> planned = _planning;
            _planning = null;
            _cancel.Dispose();
            _cancel = null;
            _revision = -1;
            FlightRecord record = state.FlightOrNull(_number);
            if (record == null || planned.IsCanceled)
            {
                // Undone meanwhile, or the scope is going.
                return;
            }

            if (planned.Status == TaskStatus.RanToCompletion)
            {
                File(record, planned.Result);
                return;
            }

            _log.Error(nameof(WatchFiling), $"{WatchTicket.TitleOf(record)}: its flight of record could not be flown " +
                $"({planned.Exception?.GetBaseException().Message}); nothing is written to the orbital registry.");
            Settle(record.Number);
        }

        /// <summary>Marked in the year, by command (it replays, and the year is saved with the registry as it now stands).</summary>
        void Settle(int number) => _company.Commands.Do(new MarkFlightFiled(number));

        public void Dispose()
        {
            if (_cancel != null)
            {
                _cancel.Cancel();
                _cancel.Dispose();
                _cancel = null;
            }

            _planning = null;
        }
    }
}
