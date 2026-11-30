using System;
using System.Collections.Generic;
using Spatium.Company.Commands;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.State;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Board;
using Spatium.Gameplay.Company.Desk;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Playtest;
using Spatium.Gameplay.Company.Proving;
using Spatium.Gameplay.Company.Session;
using Spatium.Gameplay.Company.Watch;
using Spatium.Services.Input;
using Spatium.UI.Formatting;
using VContainer.Unity;

namespace Spatium.UI.Company
{
    /// <summary>
    /// Words the jobs and the Manifest wherever they show (year-one UX §3; S8 T4) — the Jobs screen whole, the Board's two short lists
    /// — and turns their buttons into commands: sign, decline, the go, a Manifest row moved or held, the design desk opened on a job.
    /// The read models are read again only when the company changed or one of its screens came up; a rehearsal re-words the status of
    /// the rows that name the proof, and builds nothing. It holds no rule: which jobs fit, what is refused and why are the model's.
    /// </summary>
    public sealed class JobsPresenter : ITickable, IDisposable, IJobsCommands
    {
        readonly IJobsView _view;
        readonly IBoardListsView _lists;
        readonly JobsReaders _readers;
        readonly BoardLive _live;
        readonly JobsActions _actions;
        readonly ICompanyInput _input;
        readonly BoardSettings _settings;
        readonly List<ManifestRowView> _manifest = new List<ManifestRowView>();
        readonly List<ManifestLine> _rows = new List<ManifestLine>(), _short = new List<ManifestLine>();
        readonly List<JobCard> _cards = new List<JobCard>();
        readonly List<KeyedLine> _open = new List<KeyedLine>();
        readonly List<string> _names = new List<string>();
        readonly List<string> _presented = new List<string>(), _offered = new List<string>();
        bool _bound, _stale = true, _manifestPresented;
        int _revision = -1;
        CompanyScreen _screen;
        ProofActivity _activity;

        public JobsPresenter(IJobsView view, IBoardListsView lists, JobsReaders readers, BoardLive live, JobsActions actions, ICompanyInput input, BoardSettings settings)
        {
            _view = view;
            _lists = lists;
            _readers = readers;
            _live = live;
            _actions = actions;
            _input = input;
            _settings = settings;
        }

        ICompanyFormatter F => _readers.Names.Format;

        public void Tick()
        {
            if (!_bound && !Bind())
            {
                return;
            }

            if (!_live.Screens.Ready)
            {
                return;
            }

            // A key belongs to the screen that was up when it was pressed (BoardPresenter's rule).
            CompanyScreen screen = _live.Screens.Screen;
            CompanyInputFrame keys = _input.Read();
            if (screen == _screen && screen == CompanyScreen.Jobs)
            {
                Keys(keys);
                screen = _live.Screens.Screen;
            }

            if (screen != _screen)
            {
                if (_screen == CompanyScreen.Jobs)
                {
                    WithdrawChoices();
                }

                _screen = screen;
                _stale = true;
                _view.SetShown(screen == CompanyScreen.Jobs);
                _view.SetRefusal(string.Empty);
            }

            // The lists show on the Board and on Jobs only: under any other screen nothing is read until one of them comes back.
            if (_screen != CompanyScreen.Board && _screen != CompanyScreen.Jobs)
            {
                return;
            }

            if (_stale || _live.Revision.Revision != _revision)
            {
                _stale = false;
                _revision = _live.Revision.Revision;
                _activity = _live.Proofs.Current;
                Refresh();
            }

            ProofActivity activity = _live.Proofs.Current;
            if (!ReferenceEquals(activity, _activity))
            {
                _activity = activity;
                ShowStatuses();
            }
        }

        bool Bind()
        {
            if (!_view.TryBind())
            {
                return false;
            }

            _bound = true;
            _view.SetLabels(new JobsLabels
            {
                Title = JobsText.Title, Have = JobsText.Have, Manifest = JobsText.Manifest, Sign = JobsText.TakeTheJob, Decline = JobsText.Decline,
                Design = JobsText.OpenDesignDesk, Go = BoardText.GoForLaunch, Up = JobsText.Up, Down = JobsText.Down, Hold = JobsText.Hold, Release = JobsText.Release,
            });
            _lists.SetListLabels(BoardText.NextFlights, BoardText.GoForLaunch, BoardText.OpenJobsButton);
            _view.SetShown(false);
            _view.SetRefusal(string.Empty);
            _view.SignClicked += Sign;
            _view.DeclineClicked += Decline;
            _view.DesignClicked += OnDesign;
            _view.GoClicked += Go;
            _view.MoveClicked += OnMove;
            _view.HoldClicked += OnHold;
            _view.JobOptionHovered += OnJobHovered;
            _view.ManifestOptionHovered += OnManifestHovered;
            _lists.GoClicked += Go;
            _lists.JobsClicked += OnOpenJobs;
            return true;
        }

        public void Dispose()
        {
            if (!_bound)
            {
                return;
            }

            _view.SignClicked -= Sign;
            _view.DeclineClicked -= Decline;
            _view.DesignClicked -= OnDesign;
            _view.GoClicked -= Go;
            _view.MoveClicked -= OnMove;
            _view.HoldClicked -= OnHold;
            _view.JobOptionHovered -= OnJobHovered;
            _view.ManifestOptionHovered -= OnManifestHovered;
            _lists.GoClicked -= Go;
            _lists.JobsClicked -= OnOpenJobs;
        }

        void Keys(CompanyInputFrame keys)
        {
            if (keys.Back || keys.Board || keys.Jobs) _actions.Flow.Go(CompanyScreen.Board);
            else if (keys.Design)
            {
                _actions.Facts.Desk.OpeningVia(DeskVia.Key);
                _actions.Flow.Go(CompanyScreen.Design);
            }
            else if (keys.Record) _actions.Flow.Go(CompanyScreen.Record);
        }

        void OnOpenJobs() => _actions.Flow.Go(CompanyScreen.Jobs);

        public void Sign(string jobId)
        {
            CommandResult signed = _actions.Commands.Do(new SignJob(jobId));
            Refused(signed.Reasons);
            if (!signed.Accepted)
            {
                return;
            }

            Chose(jobId, "take");
            // Signed onto a slot that is already late (gate-4 C-B1): said now, not only by the stop that comes with the months.
            foreach (JobView job in _readers.Jobs.Jobs())
            {
                if (job.Id == jobId && job.FliesLate)
                {
                    _view.SetRefusal(JobsText.SignedLate(F, job));
                }
            }
        }

        public void Decline(string jobId)
        {
            CommandResult declined = _actions.Commands.Do(new DeclineJob(jobId));
            Refused(declined.Reasons);
            if (declined.Accepted)
            {
                Chose(jobId, "decline");
            }
        }

        /// <summary>
        /// The go: a first flight goes to the pad and is watched (its result comes back as the model's own stop); any other flies at once.
        /// </summary>
        public void Go(string manifestEntryId)
        {
            // The same choice the Board's stop offers on Enter ("go:" and the entry), given here by its button.
            _actions.Facts.Decisions.Made("go:" + manifestEntryId, "go");
            Refused(_actions.Watch.Go(manifestEntryId, _screen == CompanyScreen.Jobs ? FlightOfferVia.Manifest : FlightOfferVia.Card));
        }

        void OnDesign(string jobId)
        {
            Chose(jobId, "design");
            _actions.Desk.SetTarget(jobId);
            _actions.Facts.Desk.OpeningVia(DeskVia.JobCard);
            _actions.Flow.Go(CompanyScreen.Design);
        }

        void OnMove(string entryId, int by)
        {
            _actions.Facts.Decisions.Made(ManifestChoice, (by < 0 ? "up:" : "down:") + entryId);
            Refused(_actions.Commands.Do(new MoveManifestEntry(entryId, by < 0 ? ManifestMove.Earlier : ManifestMove.Later)).Reasons);
        }

        void OnHold(string entryId)
        {
            foreach (ManifestRowView row in _manifest)
            {
                if (row.EntryId == entryId)
                {
                    bool held = row.Hold == ManifestHold.Held;
                    _actions.Facts.Decisions.Made(ManifestChoice, (held ? "release:" : "hold:") + entryId);
                    Refused(_actions.Commands.Do(new SetManifestHold(entryId, held ? ManifestHold.Active : ManifestHold.Held)).Reasons);
                    return;
                }
            }
        }

        void Refused(IReadOnlyList<string> reasons)
        {
            string text = reasons.Count > 0 ? string.Join(" ", reasons) : string.Empty;
            _view.SetRefusal(text);
            _actions.Facts.Prompts.Refused(text);
        }

        // ---- What is reported of the screen's choices (the playtest log's; no rule) ----------------------------------------------------

        const string ManifestChoice = "manifest";
        static readonly string[] JobOptions = { "take", "decline", "design" }, ManifestOptions = { "up", "down", "hold" };

        static string ChoiceOf(string jobId) => "job:" + jobId;

        void OnJobHovered(string jobId, string option) => _actions.Facts.Decisions.Hovered(ChoiceOf(jobId), option);

        void OnManifestHovered(string option) => _actions.Facts.Decisions.Hovered(ManifestChoice, option);

        /// <summary>A choice made on an open job's card (a signed job's "Open design desk" is no choice about the job).</summary>
        void Chose(string jobId, string choice)
        {
            if (_presented.Contains(jobId))
            {
                _actions.Facts.Decisions.Made(ChoiceOf(jobId), choice);
            }
        }

        /// <summary>The choices on the Jobs screen as it now shows: each open job's card, and the Manifest's order when it has rows.</summary>
        void PresentChoices()
        {
            foreach (string jobId in _presented)
            {
                if (!_offered.Contains(jobId))
                {
                    _actions.Facts.Decisions.Withdrawn(ChoiceOf(jobId));
                }
            }

            _presented.Clear();
            foreach (string jobId in _offered)
            {
                _presented.Add(jobId);
                _actions.Facts.Decisions.Presented(ChoiceOf(jobId), DecisionKind.Sign, JobOptions);
            }

            if (_manifest.Count > 0 && !_manifestPresented)
            {
                _manifestPresented = true;
                _actions.Facts.Decisions.Presented(ManifestChoice, DecisionKind.ManifestOrder, ManifestOptions);
            }
        }

        void WithdrawChoices()
        {
            foreach (string jobId in _presented)
            {
                _actions.Facts.Decisions.Withdrawn(ChoiceOf(jobId));
            }

            _presented.Clear();
            if (_manifestPresented)
            {
                _manifestPresented = false;
                _actions.Facts.Decisions.Withdrawn(ManifestChoice);
            }
        }

        void Refresh()
        {
            CompanyView company = _readers.Overview.Company();
            int today = company.Today;
            _manifest.Clear();
            _manifest.AddRange(_readers.Manifest.Rows());
            IReadOnlyList<JobView> jobs = _readers.Jobs.Jobs();
            ShowManifest();
            ShowOpenJobs(jobs, company, today);
            if (_screen != CompanyScreen.Jobs)
            {
                return;
            }

            DesignView design = _readers.Names.Desk.Designs()[0];
            FactoryAndPadView factory = _readers.Factory.FactoryAndPad();
            _view.SetHeader(JobsText.Rocket(F, design, company), jobs.Count > 0 ? JobsText.Hint(F, jobs[0].Fit.SafeMarginMs) : string.Empty);
            _view.SetHave(JobsText.HavePad(F, factory, today), JobsText.HaveFactory(F, factory, design, today), JobsText.HaveCash(F, company, design));

            // Open first, then signed, then the rival's (UX §3: a job the rival has moves to the end).
            _cards.Clear();
            _offered.Clear();
            AddCards(jobs, JobStatus.Open, design, company, today);
            AddCards(jobs, JobStatus.Signed, design, company, today);
            AddCards(jobs, JobStatus.RivalSigned, design, company, today);
            _view.SetJobs(_cards, JobsText.NoJobs);
            PresentChoices();
        }

        void AddCards(IReadOnlyList<JobView> jobs, JobStatus status, DesignView design, CompanyView company, int today)
        {
            foreach (JobView job in jobs)
            {
                if (job.Status != status || job.Declined)
                {
                    continue;
                }

                var lines = new List<string> { JobsText.Customer(job), JobsText.Payload(F, job), JobsText.Carries(F, job, design), JobsText.Terms(F, job) };
                bool open = status == JobStatus.Open, offered = open && !job.IsPrize;
                if (offered)
                {
                    _offered.Add(job.Id);
                }

                // The model says which fits cannot fly as the rocket stands (FitTone's own table: short of the orbit, or too wide).
                bool cannot = BoardText.FitTone(job.Fit.State) == Tone.Short;
                _cards.Add(new JobCard(job.Id, open ? JobCardState.Open : status == JobStatus.Signed ? JobCardState.Signed : JobCardState.Rival, BoardText.JobHeading(job),
                    job.Title, JobsText.Tag(F, job, FlightOf(job)), lines, JobsText.Rival(F, job, company.RivalShortName, today), RivalTone(job), BoardText.Fit(F, job.Fit),
                    BoardText.FitTone(job.Fit.State), offered, job.FliesLate ? JobsText.Late(F, job.FlightDay, job.FliesAfterTheYear, job.DeadlineDay) : string.Empty,
                    offered && cannot ? JobsText.StretchAdvice : string.Empty));
            }
        }

        /// <summary>Where the Manifest has the job: its flight's place in pad order, or 0 when it is on none.</summary>
        int FlightOf(JobView job)
        {
            foreach (ManifestRowView row in _manifest)
            {
                if (row.EntryId == job.ManifestEntryId)
                {
                    return row.Position;
                }
            }

            return 0;
        }

        /// <summary>The rival's line is the rival's (▲ violet), and amber ◆ once its bid is near (the model says when: <see cref="JobView.RivalBidNear"/>).</summary>
        static Tone RivalTone(JobView job) => job.RivalBidNear ? Tone.Marginal : Tone.Rival;

        void ShowOpenJobs(IReadOnlyList<JobView> jobs, CompanyView company, int today)
        {
            _open.Clear();
            int open = 0;
            foreach (JobView job in jobs)
            {
                if (job.Status != JobStatus.Open || job.Declined)
                {
                    continue;
                }

                open++;
                if (_open.Count < _settings.BoardJobLines)
                {
                    _open.Add(new KeyedLine(job.Id, BoardText.OpenJobLine(F, job, company.RivalShortName, today)));
                }
            }

            _lists.SetOpenJobs(BoardText.OpenJobsTitle(F, open), _open);
        }

        /// <summary>The Manifest's rows from those read at this refresh: all of them on the Jobs screen, the next few on the Board.</summary>
        void ShowManifest()
        {
            _rows.Clear();
            _short.Clear();
            foreach (ManifestRowView row in _manifest)
            {
                _names.Clear();
                foreach (string job in row.JobIds)
                {
                    _names.Add(_readers.Names.Job(job));
                }

                string destination = _readers.Names.Destination(row.DestinationId), status = BoardText.ManifestStatus(F, row, _activity);
                bool go = row.FirstFlight && row.CanFlyNow, held = row.Hold == ManifestHold.Held;
                string late = row.Late ? JobsText.LateRow(F, row, _readers.Names.Job(row.LateJobId)) : string.Empty;
                _rows.Add(new ManifestLine(row.EntryId, JobsText.ManifestRow(F, row, destination, _names), status, row.FirstFlight, go, held, late));
                if (_short.Count < _settings.BoardManifestRows)
                {
                    _short.Add(new ManifestLine(row.EntryId, BoardText.ManifestRow(F, row, destination), status, row.FirstFlight, go, held, late));
                }
            }

            _lists.SetNextFlights(_short, BoardText.NoFlights);
            if (_screen == CompanyScreen.Jobs)
            {
                _view.SetManifest(_rows, BoardText.NoFlights);
            }
        }

        /// <summary>
        /// A rehearsal landed: the status words of the rows read at the last refresh are worded again in place — only a first flight
        /// still waiting for its proof says anything new — without asking the read models and without building a row.
        /// </summary>
        void ShowStatuses()
        {
            for (int i = 0; i < _manifest.Count; i++)
            {
                ManifestRowView row = _manifest[i];
                if (!row.FirstFlight || row.CanFlyNow)
                {
                    continue;
                }

                string status = BoardText.ManifestStatus(F, row, _activity);
                _lists.SetNextFlightStatus(i, status);
                if (_screen == CompanyScreen.Jobs)
                {
                    _view.SetManifestStatus(i, status);
                }
            }
        }
    }
}
