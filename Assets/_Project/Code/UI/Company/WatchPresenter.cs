using System;
using System.Collections.Generic;
using Spatium.Company.Commands;
using Spatium.Company.Reading;
using Spatium.Company.State;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Proving;
using Spatium.Gameplay.Company.Session;
using Spatium.Gameplay.Company.Watch;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using Spatium.UI.Formatting;

namespace Spatium.UI.Company
{
    /// <summary>The watched flight as the Watch screen uses it, as one dependency: what it reads and the spectator's commands.</summary>
    public sealed class WatchScreenFlight
    {
        public WatchScreenFlight(IWatchFlight flight, IWatchReadout readout, IWatchCommands commands, IDirectorCameraCommands camera)
        {
            Flight = flight ?? throw new ArgumentNullException(nameof(flight));
            Readout = readout ?? throw new ArgumentNullException(nameof(readout));
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
            Camera = camera ?? throw new ArgumentNullException(nameof(camera));
        }

        public IWatchFlight Flight { get; }
        public IWatchReadout Readout { get; }
        public IWatchCommands Commands { get; }
        public IDirectorCameraCommands Camera { get; }
    }

    /// <summary>The company as the Watch screen uses it, as one dependency.</summary>
    public sealed class WatchScreenCompany
    {
        public WatchScreenCompany(IWatchDeskReader desk, IProofActivityReader proofs, ICompanyCommands commands, ICompanyOverviewReader overview, ICompanyFormatter format)
        {
            Desk = desk ?? throw new ArgumentNullException(nameof(desk));
            Proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
            Overview = overview ?? throw new ArgumentNullException(nameof(overview));
            Format = format ?? throw new ArgumentNullException(nameof(format));
        }

        public IWatchDeskReader Desk { get; }
        public IProofActivityReader Proofs { get; }
        public ICompanyCommands Commands { get; }
        public ICompanyOverviewReader Overview { get; }
        public ICompanyFormatter Format { get; }
    }

    /// <summary>The Watch screen's commands for scripted runs (captures, tests): what its keys and buttons do.</summary>
    public interface IWatchScreenCommands
    {
        /// <summary><c>Enter</c>: watch the launch (the name on the pad is taken first); on the result, go to the Board.</summary>
        void Primary();

        /// <summary>The name typed on the pad at dawn, as if typed.</summary>
        void TypeName(string name);
    }

    /// <summary>
    /// Fills the Watch screen from the watched flight's read-out (year-one UX §5; S8 T6) and turns the spectator's keys and buttons into
    /// commands: the pad's panel at dawn (the new company's name, "Watch the launch", the rehearsals as the count), the webcast strip
    /// (chapters, the clock, altitude, speed against the orbit's, the fuel reserve against Prove's forecast, the flight director), the
    /// result card. Last but audio in the frame order; words are <see cref="WatchText"/>'s, numbers <see cref="ICompanyFormatter"/>'s.
    /// </summary>
    public sealed class WatchPresenter : IFramePresenter, IWatchScreenCommands, IDisposable
    {
        /// <summary>The dead-keys hint stays this long, s (UX §1.1), once per sitting.</summary>
        const float HintSeconds = 3f;

        readonly WatchView _view;
        readonly WatchScreenFlight _flight;
        readonly WatchScreenCompany _company;
        readonly IWatchInput _input;
        readonly List<WatchRow> _rows = new List<WatchRow>();
        bool _bound, _named, _hinted, _resultShown;
        float _hint;

        public WatchPresenter(WatchView view, WatchScreenFlight flight, WatchScreenCompany company, IWatchInput input)
        {
            _view = view;
            _flight = flight;
            _company = company;
            _input = input;
        }

        public void Present(float frameSeconds)
        {
            WatchTicket ticket = _company.Desk.Ticket;
            if (ticket == null || (!_bound && !Bind(ticket)))
            {
                return;
            }

            Keys(frameSeconds);
            WatchPhase phase = _flight.Flight.Phase;
            bool dawn = ticket.Occasion == WatchOccasion.Opening && phase == WatchPhase.Standby && !_flight.Flight.LaunchRequested;
            bool result = phase == WatchPhase.Result;
            _view.SetFaces(dawn, !dawn, result, result && !ticket.Record.Succeeded);
            ICompanyFormatter format = _company.Format;
            if (dawn)
            {
                _view.SetDawn(ticket.Title, WatchText.Carrying(ticket), WatchText.PadStatus(_company.Desk.Stage, _company.Proofs.Current, format),
                    WatchText.LiftOffIn(format, _flight.Flight.MissionTime), true);
                return;
            }

            Strip(ticket, format, phase);
            if (result && !_resultShown)
            {
                _resultShown = true;
                Result(ticket, format);
            }
        }

        public void Primary()
        {
            if (_flight.Flight.Phase == WatchPhase.Result)
            {
                _flight.Commands.Continue();
                return;
            }

            if (!_flight.Flight.LaunchRequested)
            {
                TakeName();
                _flight.Commands.Launch();
            }
        }

        public void TypeName(string name)
        {
            if (_bound)
            {
                _view.SetCompanyName(name);
            }
        }

        public void Dispose()
        {
            if (!_bound)
            {
                return;
            }

            _view.LaunchClicked -= Primary;
            _view.BoardClicked -= Primary;
            _view.SkipClicked -= _flight.Commands.SkipToNextBeat;
            _view.ResultClicked -= _flight.Commands.SkipToResult;
            _view.CameraClicked -= _flight.Camera.CycleShot;
        }

        bool Bind(WatchTicket ticket)
        {
            if (!_view.TryBind())
            {
                return false;
            }

            _bound = true;
            CompanyView company = _company.Overview.Company();
            _view.SetLabels(WatchText.NewCompany, WatchText.NameHint, WatchText.Clock, WatchText.Altitude, WatchText.Speed, WatchText.Reserve, WatchText.Director,
                WatchText.Footer);
            _view.SetButtons(WatchText.WatchTheLaunch, WatchText.GoToTheBoard, WatchText.Skip, WatchText.ToResult, WatchText.Camera);
            _view.SetCompanyName(company.Name);
            _view.SetPad(_company.Format.IsoDate(ticket.Record.DayOfYear), WatchText.PadSite(company.LaunchSite, company.LaunchSiteLatitudeDeg));
            _view.SetFirstTime(ticket.Record.FirstTimeItems.Count > 0 ? "First time · " + string.Join(" · ", ticket.Record.FirstTimeItems) : string.Empty);
            _view.SetHint(string.Empty);
            _view.SetDirector(string.Empty);
            _view.LaunchClicked += Primary;
            _view.BoardClicked += Primary;
            _view.SkipClicked += _flight.Commands.SkipToNextBeat;
            _view.ResultClicked += _flight.Commands.SkipToResult;
            _view.CameraClicked += _flight.Camera.CycleShot;
            return true;
        }

        void Keys(float frameSeconds)
        {
            WatchInputFrame keys = _input.Read();
            if (keys.Primary)
            {
                Primary();
            }

            if (_hint > 0)
            {
                _hint -= frameSeconds;
                if (_hint <= 0)
                {
                    _view.SetHint(string.Empty);
                }
            }

            // The name field has the keyboard: letters are the name's, not the screen's.
            if (_view.Typing)
            {
                return;
            }

            if (keys.NextBeat) _flight.Commands.SkipToNextBeat();
            if (keys.Result) _flight.Commands.SkipToResult();
            if (keys.Camera) _flight.Camera.CycleShot();
            if (keys.Leave)
            {
                // No picture-in-picture yet (UX §5.3's Board key): leaving is skipping to the result, then the Board.
                if (_flight.Flight.Phase == WatchPhase.Result)
                {
                    _flight.Commands.Continue();
                }
                else
                {
                    _flight.Commands.SkipToResult();
                }
            }

            if (keys.FlightKey && !_hinted && _flight.Flight.LaunchRequested)
            {
                _hinted = true;
                _hint = HintSeconds;
                _view.SetHint(WatchText.FlightKeys);
            }
        }

        /// <summary>The founder's name for the company, once, if it was changed (a decision like any other: it is in the year's log).</summary>
        void TakeName()
        {
            if (_named)
            {
                return;
            }

            _named = true;
            string typed = (_view.CompanyName ?? string.Empty).Trim();
            if (typed.Length > 0 && !string.Equals(typed, _company.Overview.Company().Name, StringComparison.Ordinal))
            {
                _company.Commands.Do(new NameCompany(typed));
            }
        }

        void Strip(WatchTicket ticket, ICompanyFormatter format, WatchPhase phase)
        {
            IWatchFlight flight = _flight.Flight;
            IWatchReadout readout = _flight.Readout;
            bool result = phase == WatchPhase.Result;
            double rate = flight.Rate;
            double clock = result && flight.Skipped && _company.Desk.Plan != null ? _company.Desk.Plan.Record.FlightTime : flight.MissionTime;
            _view.SetChapters(WatchText.Chapters, flight.BeatsPassed, flight.LostAtBeat);
            _view.SetLive(result ? WatchText.Result : WatchText.Live, rate > 1.01 && !result ? format.Rate(rate) : string.Empty, ticket.Title + " · " + ticket.Cargo,
                WatchText.CameraLine(_flight.Camera.Shot, _flight.Camera.Manual));
            _view.SetFigures(format.MissionClock(clock), format.Altitude(readout.Altitude), format.FlightSpeed(readout.Speed), WatchText.SpeedOf(format, readout.TargetSpeed));

            // The bar: zero at its left edge, Prove's forecast at its middle (UX §5.2).
            double proven = readout.ProvenReserve;
            double scale = proven > 0 ? 2.0 * proven : 0.05;
            _view.SetReserve(WatchText.ReserveValue(format, readout.Reserve, readout.Tone),
                WatchText.ReserveSub(readout.ReserveIsLive, result || phase == WatchPhase.Orbit || phase == WatchPhase.Released, format, proven),
                WatchText.SpareLine(format, readout.SpeedToSpare), (float)(readout.Reserve / scale), (float)(proven / scale), (int)readout.Tone);
            _view.SetDirector(WatchText.Call(readout.Call, readout.CallValue, ticket, readout, _company.Proofs.Current, format, ticket.Record.Sheet.Booster.EngineCount));
        }

        void Result(WatchTicket ticket, ICompanyFormatter format)
        {
            FlightRecord record = ticket.Record;
            WatchPlan plan = _company.Desk.Plan;
            _rows.Clear();
            if (record.Succeeded)
            {
                _rows.Add(new WatchRow("Fuel reserve at orbit", format.Percent(record.ActualReserveFraction) + " · " + WatchText.SpareLine(format, record.ActualSpeedToSpareMs)));
                _rows.Add(new WatchRow("Forecast before lift-off", format.Percent(record.NominalReserveFraction)));
                _rows.Add(new WatchRow("Booster", "expended (sea)"));
                if (record.CostM > 0)
                {
                    _rows.Add(new WatchRow("Cost of the flight", format.Money(record.CostM)));
                    _rows.Add(new WatchRow("Net", format.SignedMoney(record.PaidM - record.CostM)));
                }

                if (record.First)
                {
                    _rows.Add(new WatchRow("New route", ticket.DestinationName.ToLowerInvariant() + " — repeat flights fly themselves"));
                }

                _view.SetResult(WatchText.ResultKicker(record, format, 0), WatchText.ResultHeadline(ticket),
                    plan != null && plan.Record.ReachedOrbit
                        ? "Orbit " + format.Orbit(plan.Record.PeriapsisAltitude, plan.Record.ApoapsisAltitude, plan.Record.Inclination) + " · in orbit and in contact"
                        : string.Empty,
                    WatchText.Money(ticket, format), _rows);
                return;
            }

            double lostAt = plan != null ? plan.Record.FlightTime : 0;
            _rows.Add(new WatchRow("What happened", WatchText.WhatHappened(record, format)));
            _rows.Add(new WatchRow("What it costs", "Rocket " + format.Money(record.CostM) + " · " + ticket.Cargo + " not delivered"));
            _rows.Add(new WatchRow("What follows", "The Board has the customers' answers and what stands down."));
            _view.SetResult(WatchText.ResultKicker(record, format, lostAt), WatchText.ResultHeadline(ticket), string.Empty, string.Empty, _rows);
        }
    }
}
