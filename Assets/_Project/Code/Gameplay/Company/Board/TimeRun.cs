using System;
using System.Collections.Generic;
using Spatium.Company.Reading;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Session;
using Spatium.Services.Time;
using VContainer.Unity;

namespace Spatium.Gameplay.Company.Board
{
    /// <summary>What the Board shows of time running (UX §2.6).</summary>
    public interface ITimeRunReader
    {
        /// <summary>True while a run is being shown: the day on screen is <see cref="ShownDay"/>, behind or at the company's own.</summary>
        bool Running { get; }

        /// <summary>The day of the year on screen while <see cref="Running"/>, between whole days as it moves. Idle, the screens show the company's own today.</summary>
        double ShownDay { get; }

        /// <summary>The day the run on screen set out from.</summary>
        int FromDay { get; }

        /// <summary>Events numbered up to this had been raised when the last run began: what came after is news of the run (the notices).</summary>
        int EventsBefore { get; }

        /// <summary>Why the last press moved nothing (an open question), in the rules' words; empty otherwise.</summary>
        IReadOnlyList<string> Refusal { get; }

        /// <summary>True when the last run was stopped before the year stopped it (Space, Esc, Enter, or another screen coming up).</summary>
        bool StoppedByPlayer { get; }

        /// <summary>Moves whenever a run starts, ends or is refused: screens word the run's state again when it does.</summary>
        int Version { get; }
    }

    /// <summary>
    /// "Run to the next event" as the player sees it (UX §2.6): Enter moves past the halt on screen, or lets time run — a month of the
    /// company's at a time, each shown as days passing — until something stops it. Space, Esc or Enter again stops it at once.
    /// </summary>
    public interface ITimeRun : ITimeRunReader
    {
        /// <summary>Enter: starts a run, or stops the one being shown.</summary>
        void Press();

        /// <summary>Stops the run being shown: the day on screen is the company's, and no further month ends.</summary>
        void Stop();
    }

    /// <summary>
    /// The company's months are whole (its rules are monthly): a run ends one, shows its days going by, and ends the next only when
    /// nothing stopped — so stopping a run really stops time, at the month it had reached. The first month is shown at
    /// <see cref="BoardSettings.RunDaysPerSecond"/>; every month gets at most <see cref="BoardSettings.RunShareOfTheRest"/> of what is
    /// left of <see cref="BoardSettings.RunMostSeconds"/>, so a long gap runs faster and no run outlasts it. A press that finds the year over
    /// and nothing left to read opens the Record (UX §6). Holds no rule: the stepping is <see cref="ICompanyTimeStep"/>'s.
    /// </summary>
    public sealed class TimeRun : ITimeRun, ITickable
    {
        readonly ICompanyTimeStep _time;
        readonly IYearRunReader _halts;
        readonly ICompanyOverviewReader _overview;
        readonly ICompanyFlow _flow;
        readonly ICompanyScreenReader _screens;
        readonly ITimeProvider _clock;
        readonly BoardSettings _settings;
        double _from, _to, _seconds, _duration, _spent;

        public TimeRun(ICompanyTimeStep time, IYearRunReader halts, ICompanyOverviewReader overview, ICompanyFlow flow, ICompanyScreenReader screens, ITimeProvider clock,
            BoardSettings settings)
        {
            _screens = screens ?? throw new ArgumentNullException(nameof(screens));
            _time = time ?? throw new ArgumentNullException(nameof(time));
            _halts = halts ?? throw new ArgumentNullException(nameof(halts));
            _overview = overview ?? throw new ArgumentNullException(nameof(overview));
            _flow = flow ?? throw new ArgumentNullException(nameof(flow));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public bool Running { get; private set; }
        public double ShownDay { get; private set; }
        public int FromDay { get; private set; }
        public int EventsBefore { get; private set; }
        public IReadOnlyList<string> Refusal { get; private set; } = Array.Empty<string>();
        public int Version { get; private set; }
        public bool StoppedByPlayer { get; private set; }

        public void Press()
        {
            if (Running)
            {
                Stop();
                return;
            }

            CompanyView before = _overview.Company();
            if (before.Outcome != CompanyOutcome.Running && !_halts.Current.Waits)
            {
                // The year is over and its last stop has been read: the Record opens on its own.
                _flow.Go(CompanyScreen.Record);
                return;
            }

            int raised = _halts.EventsRaised;
            _spent = 0;
            FromDay = before.Today;
            ShownDay = before.Today;
            Refusal = Array.Empty<string>();
            if (Step(before.Today))
            {
                // Time moved (a press that only turns to the next halt leaves the last run's notices up).
                EventsBefore = raised;
            }

            Version++;
            if (!Running && _overview.Company().Outcome != CompanyOutcome.Running && !_halts.Current.Waits)
            {
                // That press read the year's last stop: the Record opens by itself (UX §6), not on one more Enter.
                _flow.Go(CompanyScreen.Record);
            }
        }

        public void Stop()
        {
            if (!Running)
            {
                return;
            }

            Running = false;
            StoppedByPlayer = true;
            ShownDay = _to;
            Version++;
        }

        public void Tick()
        {
            if (!Running)
            {
                return;
            }

            if (_screens.Screen != CompanyScreen.Board)
            {
                // Time runs on the Board only (gate-4 C-S1): read here, so no month can end in the frame another screen came up.
                Stop();
                return;
            }

            float dt = _clock.UnscaledDeltaTime;
            _seconds += dt;
            _spent += dt;
            if (_seconds < _duration)
            {
                ShownDay = _from + (_to - _from) * (_seconds / _duration);
                return;
            }

            ShownDay = _to;
            if (_halts.Current.Waits || _overview.Company().Outcome != CompanyOutcome.Running || !Step((int)_to))
            {
                Running = false;
                Version++;
            }
        }

        /// <summary>One step of the year; true when a month ended and its days are now being shown.</summary>
        bool Step(int today)
        {
            RunResult step = _time.Step();
            if (step.MonthsEnded == 0)
            {
                Refusal = step.Reasons;
                Running = false;
                return false;
            }

            _from = today;
            _to = _overview.Company().Today;
            _seconds = 0;
            StoppedByPlayer = false;
            _duration = Math.Min(Math.Max(0.0, _to - _from) / _settings.RunDaysPerSecond, Math.Max(0.0, _settings.RunMostSeconds - _spent) * _settings.RunShareOfTheRest);
            Running = true;
            return true;
        }
    }
}
