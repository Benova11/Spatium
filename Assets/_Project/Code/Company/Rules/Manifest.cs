using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    public enum ManifestMove
    {
        Earlier = 0,
        Later = 1,
    }

    /// <summary>
    /// The Manifest (UX spec §3, decision (c)): the ordered queue of planned flights. Signed jobs are placed on the first flight that
    /// can carry them; the player reorders, holds, adds route flights and gives the go for first flights.
    /// </summary>
    public interface IManifest : IManifestQuery
    {
        /// <summary>Put every signed job that is on no flight onto one: an existing flight to its orbit with room, else a new one on the best design.</summary>
        void PlaceSignedJobs(CompanyState state);

        /// <summary>Plan a flight explicitly: a design, a destination, the signed jobs (taken off other flights), the spare room's use.</summary>
        RuleResult Plan(CompanyState state, string designId, string destinationId, IReadOnlyList<string> jobIds, SpareRoomUse spareRoom);

        RuleResult Move(CompanyState state, string entryId, ManifestMove move);
        RuleResult SetHold(CompanyState state, string entryId, ManifestHold hold);
        RuleResult SetSpareRoom(CompanyState state, string entryId, SpareRoomUse spareRoom);

        /// <summary>Take a flight off the Manifest; its jobs go back to "not on a flight yet" and are placed again.</summary>
        RuleResult Remove(CompanyState state, string entryId);
    }

    /// <summary>What the Manifest's entries stand for. Changes nothing (what a read model is given).</summary>
    public interface IManifestQuery
    {
        /// <summary>The order a Manifest entry stands for.</summary>
        FlightOrder OrderOf(ManifestEntry entry);

        /// <summary>
        /// The month the flight at <paramref name="position"/> (0 = first in pad order) is expected to fly: this month when a rocket
        /// is ready for it, else the month after the factory finishes the one it needs. The one home of that estimate — the Manifest's
        /// dates and the late-slot warning both read it. Not clamped to the year: a flight past December has a month past it.
        /// </summary>
        int FlightMonth(CompanyState state, int position);

        /// <summary>
        /// True when a signed job is on a flight expected to fly after its deadline (UX spec §2.6: "a deadline you will miss");
        /// <paramref name="flightMonth"/> is that flight's month. False for a job on no flight, or on one in time.
        /// </summary>
        bool FliesLate(CompanyState state, JobState job, out int flightMonth);
    }

    public sealed class Manifest : IManifest
    {
        readonly ScenarioDefinition _scenario;
        readonly IDesignPerformance _performance;
        readonly ISheetMapper _mapper;
        readonly IEngineLinesQuery _engines;
        readonly IFactory _factory;

        public Manifest(ScenarioDefinition scenario, IDesignPerformance performance, ISheetMapper mapper, IEngineLinesQuery engines, IFactory factory)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _performance = performance ?? throw new ArgumentNullException(nameof(performance));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _engines = engines ?? throw new ArgumentNullException(nameof(engines));
        }

        public FlightOrder OrderOf(ManifestEntry entry) => new FlightOrder(entry.DesignId, entry.DestinationId, entry.JobIds, entry.SpareRoom);

        public int FlightMonth(CompanyState s, int position)
        {
            // The i-th flight needs the (i+1)-th rocket: ready ones fly now, later ones when the factory finishes them.
            var waiting = position + 1 - s.Factory.RocketsReady;
            var months = waiting <= 0 ? 0 : (int)Math.Ceiling((waiting - s.Factory.Progress) / _factory.RocketsPerMonth(s) - 1e-9);
            return s.Month + Math.Max(0, months);
        }

        public bool FliesLate(CompanyState s, JobState job, out int flightMonth)
        {
            flightMonth = -1;
            if (job.Status != JobStatus.Signed)
                return false;
            var position = s.Manifest.FindIndex(e => e.JobIds.Contains(job.JobId));
            if (position < 0)
                return false;
            flightMonth = FlightMonth(s, position);
            return flightMonth > job.DeadlineMonth;
        }

        public void PlaceSignedJobs(CompanyState s)
        {
            Prune(s);
            foreach (var job in s.Jobs)
            {
                if (job.Status != JobStatus.Signed || IsPlaced(s, job.JobId))
                    continue;
                var def = _scenario.Job(job.JobId);
                var entry = FlightWithRoom(s, def);
                if (entry != null)
                {
                    entry.JobIds.Add(def.Id);
                    continue;
                }
                var design = BestDesignFor(s, def);
                if (design == null)
                    continue;
                s.Manifest.Add(NewEntry(s, design.Id, def.DestinationId, new List<string> { def.Id }, DefaultSpareRoom(s, def.DestinationId)));
            }
        }

        public RuleResult Plan(CompanyState s, string designId, string destinationId, IReadOnlyList<string> jobIds, SpareRoomUse spareRoom)
        {
            if (!s.HasDesign(designId))
                return RuleResult.Refused("No rocket.");
            if (!_scenario.HasDestination(destinationId))
                return RuleResult.Refused("There is no such destination.");
            var ids = new List<string>();
            foreach (var id in jobIds ?? Array.Empty<string>())
            {
                if (!s.HasJob(id) || !Flyable(s, id))
                    return RuleResult.Refused("Only signed jobs (or an open prize) go on a flight.");
                if (_scenario.Job(id).DestinationId != destinationId)
                    return RuleResult.Refused(_scenario.Job(id).Name + " goes to " + _scenario.Destination(_scenario.Job(id).DestinationId).Name.ToLowerInvariant() + ".");
                if (!ids.Contains(id))
                    ids.Add(id);
            }
            foreach (var e in s.Manifest)
                e.JobIds.RemoveAll(ids.Contains);
            s.Manifest.Add(NewEntry(s, designId, destinationId, ids, spareRoom));
            Prune(s);
            return RuleResult.Done;
        }

        public RuleResult Move(CompanyState s, string entryId, ManifestMove move)
        {
            var i = s.Manifest.FindIndex(e => e.Id == entryId);
            if (i < 0)
                return RuleResult.Refused("There is no such flight on the Manifest.");
            var j = move == ManifestMove.Earlier ? i - 1 : i + 1;
            if (j < 0 || j >= s.Manifest.Count)
                return RuleResult.Refused(move == ManifestMove.Earlier ? "It is already first." : "It is already last.");
            var entry = s.Manifest[i];
            s.Manifest[i] = s.Manifest[j];
            s.Manifest[j] = entry;
            return RuleResult.Done;
        }

        public RuleResult SetHold(CompanyState s, string entryId, ManifestHold hold)
        {
            var e = s.ManifestEntryOrNull(entryId);
            if (e == null)
                return RuleResult.Refused("There is no such flight on the Manifest.");
            if (e.Hold == hold)
                return RuleResult.Refused(hold == ManifestHold.Held ? "It is already held." : "It is not held.");
            e.Hold = hold;
            return RuleResult.Done;
        }

        public RuleResult SetSpareRoom(CompanyState s, string entryId, SpareRoomUse spareRoom)
        {
            var e = s.ManifestEntryOrNull(entryId);
            if (e == null)
                return RuleResult.Refused("There is no such flight on the Manifest.");
            e.SpareRoom = spareRoom;
            return RuleResult.Done;
        }

        public RuleResult Remove(CompanyState s, string entryId)
        {
            var e = s.ManifestEntryOrNull(entryId);
            if (e == null)
                return RuleResult.Refused("There is no such flight on the Manifest.");
            s.Manifest.Remove(e);
            PlaceSignedJobs(s);
            return RuleResult.Done;
        }

        /// <summary>Drop jobs that are no longer signed, and job flights left with nothing on them.</summary>
        void Prune(CompanyState s)
        {
            foreach (var e in s.Manifest)
                e.JobIds.RemoveAll(id => !Flyable(s, id));
            s.Manifest.RemoveAll(e => e.JobIds.Count == 0 && e.SpareRoom == SpareRoomUse.LeaveEmpty);
        }

        bool Flyable(CompanyState s, string jobId)
        {
            var j = s.Job(jobId);
            return j.Status == JobStatus.Signed || (j.Status == JobStatus.Open && _scenario.Job(jobId).IsPrize);
        }

        static bool IsPlaced(CompanyState s, string jobId) => s.Manifest.Exists(e => e.JobIds.Contains(jobId));

        ManifestEntry FlightWithRoom(CompanyState s, JobDefinition def)
        {
            foreach (var e in s.Manifest)
            {
                if (e.DestinationId != def.DestinationId || !s.HasDesign(e.DesignId))
                    continue;
                var d = s.Design(e.DesignId);
                if (!Fits(d.Sheet.FairingId, def.FairingId))
                    continue;
                var mass = def.PayloadKg;
                foreach (var id in e.JobIds)
                    mass += _scenario.Job(id).PayloadKg;
                if (mass <= _performance.PayloadWithMarginKg(s, _mapper.ToFlight(d.Sheet), def.DestinationId, _scenario.Tunables.Fit.SafeMarginMs))
                    return e;
            }
            return null;
        }

        /// <summary>The design to carry a job: one with qualified engines and the nose cover that can reach with it — fitting with margin first, then a proven route, then sheet order.</summary>
        DesignState BestDesignFor(CompanyState s, JobDefinition def)
        {
            DesignState best = null;
            var bestScore = int.MinValue;
            foreach (var d in s.Designs)
            {
                if (!Fits(d.Sheet.FairingId, def.FairingId) || _engines.NeedingQualification(s, d.Sheet).Count > 0)
                    continue;
                var sheet = _mapper.ToFlight(d.Sheet);
                if (_performance.MaxPayloadKg(s, sheet, def.DestinationId) < def.PayloadKg)
                    continue;
                var score = (def.PayloadKg <= _performance.PayloadWithMarginKg(s, sheet, def.DestinationId, _scenario.Tunables.Fit.SafeMarginMs) ? 2 : 0) +
                            (d.Proven.Contains(def.DestinationId) ? 1 : 0);
                if (score > bestScore)
                {
                    best = d;
                    bestScore = score;
                }
            }
            return best;
        }

        SpareRoomUse DefaultSpareRoom(CompanyState s, string destinationId)
        {
            var band = s.Constellation;
            return band.ShellId.Length > 0 && _scenario.Constellation.Shell(band.ShellId).DestinationId == destinationId ? SpareRoomUse.OwnSatellites : SpareRoomUse.LeaveEmpty;
        }

        bool Fits(string designFairing, string payloadFairing) => Rank(designFairing) >= Rank(payloadFairing);

        int Rank(string fairingId)
        {
            for (var i = 0; i < _scenario.Fairings.Count; i++)
                if (_scenario.Fairings[i].Id == fairingId)
                    return i;
            return -1;
        }

        static ManifestEntry NewEntry(CompanyState s, string designId, string destinationId, List<string> jobIds, SpareRoomUse spareRoom) => new ManifestEntry
        {
            Id = "m" + (++s.NextManifestNumber).ToString(CultureInfo.InvariantCulture), DesignId = designId, DestinationId = destinationId, JobIds = jobIds,
            SpareRoom = spareRoom,
        };
    }

    /// <summary>Launches from the Manifest: route flights on their own, first flights on the player's go.</summary>
    public interface IManifestDispatcher
    {
        /// <summary>Fly every active route flight that pad and factory allow, in Manifest order.</summary>
        void LaunchRouteFlights(CompanyState state);

        /// <summary>The player's go: fly this entry now (a first flight, or a route flight ahead of time).</summary>
        RuleResult Go(CompanyState state, string entryId);
    }

    public sealed class ManifestDispatcher : IManifestDispatcher
    {
        readonly IManifest _manifest;
        readonly IFlightPlanner _planner;
        readonly IFlightOperations _flights;

        public ManifestDispatcher(IManifest manifest, IFlightPlanner planner, IFlightOperations flights)
        {
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            _planner = planner ?? throw new ArgumentNullException(nameof(planner));
            _flights = flights ?? throw new ArgumentNullException(nameof(flights));
        }

        public void LaunchRouteFlights(CompanyState s)
        {
            var flew = true;
            while (flew && !s.IsOver())
            {
                flew = false;
                foreach (var e in s.Manifest.ToArray())
                {
                    if (e.Hold == ManifestHold.Held)
                        continue;
                    var plan = _planner.Plan(s, _manifest.OrderOf(e));
                    if (plan.First || !plan.CanFly)
                        continue;
                    Launch(s, e);
                    flew = true;
                    break;
                }
            }
        }

        public RuleResult Go(CompanyState s, string entryId)
        {
            var e = s.ManifestEntryOrNull(entryId);
            if (e == null)
                return RuleResult.Refused("There is no such flight on the Manifest.");
            var result = _flights.Fly(s, _manifest.OrderOf(e));
            if (!result.Accepted)
                return result;
            s.Manifest.Remove(e);
            _manifest.PlaceSignedJobs(s);
            return RuleResult.Done;
        }

        void Launch(CompanyState s, ManifestEntry e)
        {
            if (_flights.Fly(s, _manifest.OrderOf(e)).Accepted)
            {
                s.Manifest.Remove(e);
                _manifest.PlaceSignedJobs(s);
            }
        }
    }
}
