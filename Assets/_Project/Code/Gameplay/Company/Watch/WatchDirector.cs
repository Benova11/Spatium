using System;
using System.Collections.Generic;
using Spatium.Core.Proving;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Session;
using Spatium.Services.Diagnostics;

namespace Spatium.Gameplay.Company.Watch
{
    /// <summary>Where a watched flight stands.</summary>
    public enum WatchPhase
    {
        /// <summary>On the pad: the launch has not been asked for, or the day's flight is not planned yet.</summary>
        Standby = 0,
        Countdown = 1,
        Ascent = 2,

        /// <summary>Cut-off: in its orbit, the payload still aboard.</summary>
        Orbit = 3,
        Released = 4,

        /// <summary>The ascent ended without the orbit; the moment is held before the card.</summary>
        Lost = 5,

        /// <summary>The result is on screen (after the flight, or skipped to).</summary>
        Result = 6,
    }

    /// <summary>The beats of a launch to orbit, in order (the webcast's timeline).</summary>
    public enum WatchBeatKind
    {
        LiftOff = 0,
        MaxQ = 1,
        Staging = 2,
        NoseCover = 3,
        CutOff = 4,
        Release = 5,
    }

    /// <summary>One beat: when it is due, s from lift-off (NaN: not on this flight).</summary>
    public readonly struct WatchBeat
    {
        public WatchBeat(WatchBeatKind kind, double time)
        {
            Kind = kind;
            Time = time;
        }

        public WatchBeatKind Kind { get; }
        public double Time { get; }
    }

    /// <summary>The watched flight as its screens and cameras read it (continuous: read every frame).</summary>
    public interface IWatchFlight
    {
        WatchPhase Phase { get; }

        /// <summary>Mission time, s: negative while the count runs, from lift-off after it.</summary>
        double MissionTime { get; }

        /// <summary>True once the launch has been asked for (a first flight's go already did; the opening flight waits for the founder).</summary>
        bool LaunchRequested { get; }

        /// <summary>The playback rate in effect.</summary>
        double Rate { get; }

        /// <summary>The flight's beats on the nominal timeline, in order; empty until the day's flight is planned.</summary>
        IReadOnlyList<WatchBeat> Beats { get; }

        /// <summary>Beats behind the flight (0 before lift-off).</summary>
        int BeatsPassed { get; }

        /// <summary>The beat the flight was lost at (index into <see cref="Beats"/>: the first not passed); −1 when it was not lost.</summary>
        int LostAtBeat { get; }

        /// <summary>True when the result came by skipping (the record's, not the scene's).</summary>
        bool Skipped { get; }

        /// <summary>The scene's flight against its record, once the ascent ended in the scene; null before that and when skipped.</summary>
        WatchLiveCheck Check { get; }

        /// <summary>The propulsion was lost in the scene (the draw's failure has happened).</summary>
        bool PropulsionLost { get; }
    }

    /// <summary>What a spectator can do (UX §5.3: no control of the vehicle at all).</summary>
    public interface IWatchCommands
    {
        /// <summary>"Watch the launch": the count starts when the day's flight is ready.</summary>
        void Launch();

        /// <summary>To just before the next beat (the count's end, the next chapter, the release, the result).</summary>
        void SkipToNextBeat();

        /// <summary>To the result: the flight of record as it stands, the scene left where it is.</summary>
        void SkipToResult();

        /// <summary>Leave the result for the Board (the flight is booked to the company).</summary>
        void Continue();

        /// <summary>Leave the result for the design desk (a lost flight's card offers it).</summary>
        void ContinueToDesk();
    }

    /// <summary>
    /// Flies the watched flight (S8 T6): waits on the pad for the day's plan and the launch, counts down, engages the proof's program on
    /// the vehicle — the only input it ever gets —, loses the propulsion when the draw says a part fails, and follows the ascent with
    /// the headless runner's own verdict. It sets the playback for a spectator (UX §5.3: 1× around every beat and for the end of the
    /// burn, faster between, the coast run through) and takes extra steps when asked to skip. After cut-off the payload is released;
    /// then, or when the flight is lost, the result. First in the frame order: what it does is seen the same frame.
    /// </summary>
    public sealed class WatchDirector : IFramePresenter, IWatchFlight, IWatchCommands
    {
        /// <summary>Extra fixed steps a frame while skipping ahead (a few seconds of flight a frame).</summary>
        const int SkipStepsPerFrame = 120;

        /// <summary>A skip stops this long before the beat it runs to, s (the beat itself is watched).</summary>
        const double SkipLead = 3.0;

        readonly IWatchDesk _desk;
        readonly IWatchSimulation _sim;
        readonly WatchSettings _settings;
        readonly ILogService _log;
        readonly List<WatchBeat> _beats = new List<WatchBeat>();
        WatchPlan _plan;
        // The count runs on the simulation's clock to _zero, the time lift-off is due (NaN until the count starts): the scene lifts off
        // when the calendar — and so the orbital records — say it does, whatever the frames did.
        double _count, _zero = double.NaN, _liftOff = double.NaN, _cutOff = double.NaN, _hold, _skipTo = double.NaN;
        bool _engaged, _concluded;
        double _watched;

        public WatchDirector(IWatchDesk desk, IWatchSimulation sim, WatchSettings settings, ILogService log)
        {
            _desk = desk ?? throw new ArgumentNullException(nameof(desk));
            _sim = sim ?? throw new ArgumentNullException(nameof(sim));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _count = settings.Countdown;
            // A first flight's go has been given on the Board; the opening flight waits for "Watch the launch".
            LaunchRequested = desk.Ticket != null && desk.Ticket.Occasion != WatchOccasion.Opening;
        }

        public WatchPhase Phase { get; private set; }
        public bool LaunchRequested { get; private set; }
        public double Rate => _sim.Rate;
        public IReadOnlyList<WatchBeat> Beats => _beats;
        public int LostAtBeat { get; private set; } = -1;
        public bool Skipped { get; private set; }
        public WatchLiveCheck Check { get; private set; }
        public bool PropulsionLost { get; private set; }

        public double MissionTime => double.IsNaN(_liftOff) ? -_count : _sim.Time - _liftOff;

        public int BeatsPassed
        {
            get
            {
                if (Phase == WatchPhase.Result && Skipped)
                {
                    // Skipped: the record's flight, whole (before its plan is in: what the company's resolution says).
                    return (_plan != null ? _plan.Record.ReachedOrbit : _desk.Ticket == null || _desk.Ticket.Record.Succeeded) ? _beats.Count : Math.Max(0, LostAtBeat);
                }

                if (double.IsNaN(_liftOff))
                {
                    return 0;
                }

                double time = MissionTime;
                int passed = 0;
                for (int i = 0; i < _beats.Count; i++)
                {
                    // The last two are the flight's own: cut-off when the ascent ended in orbit, the release when the payload went.
                    WatchBeatKind kind = _beats[i].Kind;
                    bool behind = kind == WatchBeatKind.CutOff ? Phase == WatchPhase.Orbit || Phase == WatchPhase.Released || (Phase == WatchPhase.Result && !double.IsNaN(_cutOff))
                        : kind == WatchBeatKind.Release ? Phase == WatchPhase.Released || (Phase == WatchPhase.Result && Check != null && Check.ReachedOrbit)
                        : !double.IsNaN(_beats[i].Time) && time >= _beats[i].Time;
                    if (behind)
                    {
                        passed = i + 1;
                    }
                }

                return passed;
            }
        }

        public void Launch() => LaunchRequested = true;

        public void SkipToNextBeat()
        {
            switch (Phase)
            {
                case WatchPhase.Countdown:
                    _zero = Math.Min(_zero, _sim.Time + LiftOffDelay + 1.0);
                    break;
                case WatchPhase.Ascent:
                    _skipTo = NextBeatTime() - SkipLead;
                    break;
                case WatchPhase.Orbit:
                    _skipTo = _cutOff + _settings.ReleaseDelay;
                    break;
                case WatchPhase.Released:
                case WatchPhase.Lost:
                    Phase = WatchPhase.Result;
                    break;
            }
        }

        public void SkipToResult()
        {
            if (Phase == WatchPhase.Result)
            {
                return;
            }

            Skipped = Phase != WatchPhase.Released && Phase != WatchPhase.Lost;
            if (Skipped && _plan != null && !_plan.Record.ReachedOrbit && LostAtBeat < 0)
            {
                LostAtBeat = BeatAt(_plan.Record.Timeline.EndTime);
            }

            Phase = WatchPhase.Result;
            _sim.SetRate(1);
        }

        public void Continue() => Leave(CompanyScreen.Board);

        public void ContinueToDesk() => Leave(CompanyScreen.Design);

        void Leave(CompanyScreen next)
        {
            if (Phase != WatchPhase.Result || _concluded)
            {
                return;
            }

            _concluded = true;
            _desk.Conclude(new WatchLeave(_watched, !double.IsNaN(_liftOff), Skipped, next));
        }

        public void Present(float frameSeconds)
        {
            if (Phase == WatchPhase.Result)
            {
                return;
            }

            if (_plan == null)
            {
                if (_desk.Stage != WatchStage.Ready)
                {
                    return;
                }

                _plan = _desk.Plan;
                BuildBeats();
            }

            if (Phase != WatchPhase.Standby)
            {
                // The flight itself is on screen: what the spectator watched of it, in their own seconds.
                _watched += frameSeconds;
            }

            switch (Phase)
            {
                case WatchPhase.Standby:
                    _sim.SetRate(1);
                    if (LaunchRequested)
                    {
                        _zero = _sim.Time + _settings.Countdown;
                        Phase = WatchPhase.Countdown;
                    }

                    break;
                case WatchPhase.Countdown:
                    Count();
                    break;
                case WatchPhase.Ascent:
                    Fly();
                    break;
                case WatchPhase.Orbit:
                    Coast();
                    break;
                case WatchPhase.Released:
                case WatchPhase.Lost:
                    _sim.SetRate(1);
                    _hold -= frameSeconds;
                    if (_hold <= 0)
                    {
                        Phase = WatchPhase.Result;
                    }

                    break;
            }
        }

        double LiftOffDelay => double.IsNaN(_plan.Nominal.Timeline.LiftOffDelay) ? 0 : _plan.Nominal.Timeline.LiftOffDelay;

        void Count()
        {
            _sim.SetRate(1);
            _count = _zero - _sim.Time;
            if (!_engaged && _count <= LiftOffDelay)
            {
                _engaged = true;
                _sim.Engage(_plan.Program);
            }

            if (_engaged && _sim.TryVehicle(out IVehicleReader vehicle) && vehicle.Situation != Situation.Prelaunch)
            {
                _liftOff = _sim.Time;
                Phase = WatchPhase.Ascent;
            }
            else if (_engaged && _count < -AscentRunner.PadTimeout)
            {
                // It never left the pad (the record says so too, or the scene disagrees: the check tells).
                End(AscentVerdict.Ended);
            }
        }

        void Fly()
        {
            if (!After())
            {
                return;
            }

            _sim.SetRate(PlaybackRate());
            if (double.IsNaN(_skipTo))
            {
                return;
            }

            for (int i = 0; i < SkipStepsPerFrame && Phase == WatchPhase.Ascent && MissionTime < _skipTo; i++)
            {
                _sim.Step();
                if (!After())
                {
                    return;
                }
            }

            if (MissionTime >= _skipTo)
            {
                _skipTo = double.NaN;
            }
        }

        /// <summary>After a step of the ascent: the draw's failure when its time has come, then the runner's verdict. False once the ascent is over.</summary>
        bool After()
        {
            if (!PropulsionLost && _plan.Loss.Planned && MissionTime >= _plan.Loss.AfterLiftOff)
            {
                PropulsionLost = true;
                LostAtBeat = BeatsPassed;
                _sim.LoseEngines();
                // The flight is lost here (UX §5.4: the moment is held, then the card): what the dead vehicle does next — a stage
                // dropped, a long fall — is the record's to finish, not the spectator's to sit through.
                End(AscentVerdict.Ended);
                return false;
            }

            AscentVerdict verdict = _sim.Verdict(_plan.Program);
            if (verdict == AscentVerdict.Flying)
            {
                return true;
            }

            End(verdict);
            return false;
        }

        /// <summary>The ascent ended in the scene: checked against its record, then the orbit's coast to the release, or the loss held.</summary>
        void End(AscentVerdict verdict)
        {
            Check = _sim.Check(_plan.Record, _liftOff, _settings, verdict);
            _skipTo = double.NaN;
            _log.Info(nameof(WatchDirector), $"Watched flight ended in the scene at T+{Check.FlightTime:F1} s: " +
                (Check.ReachedOrbit ? $"orbit {Check.ApoapsisAltitude / 1000:F1} × {Check.PeriapsisAltitude / 1000:F1} km at {Check.Inclination * 180 / Math.PI:F3}°, {Check.Spare:F1} m/s left"
                    : "no orbit") +
                $"; its record: {_plan.Record}; same verdict: {Check.SameVerdict}, same orbit: {Check.SameOrbit}.");
            if (!Check.Agrees)
            {
                _log.Error(nameof(WatchDirector), "The watched flight and its record disagree (the record is what the company books).");
            }

            if (Check.ReachedOrbit)
            {
                _cutOff = MissionTime;
                Phase = WatchPhase.Orbit;
            }
            else
            {
                if (LostAtBeat < 0)
                {
                    LostAtBeat = BeatsPassed;
                }

                _hold = _settings.FailureHold;
                Phase = WatchPhase.Lost;
            }
        }

        void Coast()
        {
            double release = _cutOff + _settings.ReleaseDelay;
            _sim.SetRate(1);
            for (int i = 0; i < SkipStepsPerFrame && !double.IsNaN(_skipTo) && MissionTime < _skipTo; i++)
            {
                _sim.Step();
            }

            if (MissionTime >= release)
            {
                _skipTo = double.NaN;
                _sim.ReleasePayload(_settings.ReleaseSpeed);
                _hold = _settings.ResultDelay;
                Phase = WatchPhase.Released;
            }
        }

        /// <summary>
        /// UX §5.3: 1× from a little before each beat to a little after it and for the end of the burn; between beats the booster's climb
        /// and the upper stage's burn run faster, and an unpowered stretch runs at the coast's rate. The simulation's own warp limits
        /// decide what of it takes effect.
        /// </summary>
        double PlaybackRate()
        {
            double time = MissionTime;
            double end = double.NaN, staging = double.NaN;
            for (int i = 0; i < _beats.Count; i++)
            {
                WatchBeat beat = _beats[i];
                if (beat.Kind == WatchBeatKind.Release || double.IsNaN(beat.Time))
                {
                    continue;
                }

                if (beat.Kind == WatchBeatKind.CutOff)
                {
                    end = beat.Time;
                    continue;
                }

                if (beat.Kind == WatchBeatKind.Staging)
                {
                    staging = beat.Time;
                }

                if (time >= beat.Time - _settings.ChapterRealTime && time <= beat.Time + _settings.ChapterRealTime)
                {
                    return 1;
                }
            }

            if (PropulsionLost || (!double.IsNaN(end) && time >= end - _settings.LastSecondsAtRealTime))
            {
                return 1;
            }

            if (_sim.TryVehicle(out IVehicleReader vehicle) && vehicle.Throttle <= 0 && time > _settings.ChapterRealTime)
            {
                return _settings.CoastRate;
            }

            return double.IsNaN(staging) || time < staging ? _settings.BoostRate : _settings.UpperRate;
        }

        double NextBeatTime()
        {
            int next = BeatsPassed;
            while (next < _beats.Count && double.IsNaN(_beats[next].Time))
            {
                next++;
            }

            return next < _beats.Count ? _beats[next].Time : double.PositiveInfinity;
        }

        /// <summary>The index of the first beat due after <paramref name="time"/> (the beat a flight ending then was lost at).</summary>
        int BeatAt(double time)
        {
            int passed = 0;
            for (int i = 0; i < _beats.Count; i++)
            {
                if (!double.IsNaN(_beats[i].Time) && time >= _beats[i].Time)
                {
                    passed = i + 1;
                }
            }

            return Math.Min(passed, _beats.Count - 1);
        }

        /// <summary>The beats on the nominal flight's timeline (the day's own flight differs by seconds; a lost flight never reaches the later ones).</summary>
        void BuildBeats()
        {
            AscentTimeline line = (_plan.Record.ReachedOrbit ? _plan.Record : _plan.Nominal).Timeline;
            _beats.Clear();
            _beats.Add(new WatchBeat(WatchBeatKind.LiftOff, 0));
            _beats.Add(new WatchBeat(WatchBeatKind.MaxQ, line.MaxDynamicPressureTime));
            _beats.Add(new WatchBeat(WatchBeatKind.Staging, WatchTimeline.StagingTime(line)));
            _beats.Add(new WatchBeat(WatchBeatKind.NoseCover, WatchTimeline.NoseCoverTime(line)));
            _beats.Add(new WatchBeat(WatchBeatKind.CutOff, line.EndTime));
            _beats.Add(new WatchBeat(WatchBeatKind.Release, line.EndTime + _settings.ReleaseDelay));
        }
    }
}
