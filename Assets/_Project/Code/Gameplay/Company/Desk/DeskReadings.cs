using System;
using System.Collections.Generic;
using System.Diagnostics;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Session;

namespace Spatium.Gameplay.Company.Desk
{
    /// <summary>What a draft would do, read for one sheet on the company as it stood at one revision (immutable).</summary>
    public sealed class DeskReading
    {
        public DeskReading(string designId, DesignSheet sheet, string targetJobId, int revision, DraftReadout readout, double workMilliseconds)
        {
            DesignId = designId;
            Sheet = sheet;
            TargetJobId = targetJobId;
            Revision = revision;
            Readout = readout;
            WorkMilliseconds = workMilliseconds;
        }

        public string DesignId { get; }
        public DesignSheet Sheet { get; }
        public string TargetJobId { get; }
        public int Revision { get; }
        public DraftReadout Readout { get; }

        /// <summary>What the reading cost on the desk's thread, ms (the instant estimate's payload searches).</summary>
        public double WorkMilliseconds { get; }
    }

    /// <summary>The chief engineer's three proposals for one target on the company as it stood at one revision (immutable).</summary>
    public sealed class DeskProposals
    {
        public DeskProposals(string key, string designId, string targetJobId, int revision, IReadOnlyList<DesignProposal> proposals, double workMilliseconds)
        {
            Key = key;
            DesignId = designId;
            TargetJobId = targetJobId;
            Revision = revision;
            Proposals = proposals;
            WorkMilliseconds = workMilliseconds;
        }

        /// <summary>The asker's own mark for the question (<see cref="DeskQuestion.Key"/>): it tells which of its questions this answers.</summary>
        public string Key { get; }

        public string DesignId { get; }
        public string TargetJobId { get; }
        public int Revision { get; }
        public IReadOnlyList<DesignProposal> Proposals { get; }
        public double WorkMilliseconds { get; }
    }

    /// <summary>What the desk asks the read models about a draft: the design it is drawn from, the sheet, and the job it is aimed at.</summary>
    public sealed class DeskQuestion
    {
        public DeskQuestion(string key, string designId, DesignSheet sheet, string targetJobId, ProposalTarget target)
        {
            Key = key ?? string.Empty;
            DesignId = designId ?? string.Empty;
            Sheet = sheet;
            TargetJobId = targetJobId ?? string.Empty;
            Target = target;
        }

        /// <summary>The asker's own mark, handed back with the answer; may be empty.</summary>
        public string Key { get; }

        public string DesignId { get; }
        public DesignSheet Sheet { get; }
        public string TargetJobId { get; }

        /// <summary>Null when the desk has no target.</summary>
        public ProposalTarget Target { get; }
    }

    /// <summary>
    /// The desk's read models, read off the frame (S8 T5): what a draft would carry (<see cref="IDesignDeskReader.Draft(CompanyState,string,DesignSheet,ProposalTarget)"/>,
    /// tens of milliseconds a sheet the estimator has not seen) and the chief engineer's proposals (a search of every sheet: seconds).
    /// Each is read on a copy of the company made on the main thread, and handed back there; a newer question replaces one still
    /// waiting, so a held stepper asks once per answer, not once per press.
    /// </summary>
    public interface IDeskReadings
    {
        /// <summary>The sheet's ranges (fixed for a year); null until the first reading is in.</summary>
        SheetOptions Options { get; }

        /// <summary>The newest reading; null before the first. It may be of an older sheet than the last asked: <see cref="DeskReading.Sheet"/> says which.</summary>
        DeskReading Reading { get; }

        /// <summary>The newest proposals; null before the first. They may be for an older target or revision: the record says which.</summary>
        DeskProposals Proposals { get; }

        /// <summary>Moves when a reading or proposals came in.</summary>
        int Version { get; }

        /// <summary>The longest <see cref="Ask"/> and <see cref="AskProposals"/> took on the calling thread so far, ms (the copy of the company).</summary>
        double LongestAskMilliseconds { get; }

        void Ask(DeskQuestion question);

        void AskProposals(DeskQuestion question);
    }

    public sealed class DeskReadings : IDeskReadings
    {
        readonly ICompanyStateSource _source;
        readonly ICompanyStateCopier _copier;
        readonly ICompanyRevision _revision;
        readonly IDesignDeskReader _reader;
        readonly IDeskWorker _worker;
        DeskQuestion _wanted, _wantedProposals;
        bool _reading, _proposing;
        CompanyState _copy;
        int _copyRevision = -1;

        public DeskReadings(ICompanyStateSource source, ICompanyStateCopier copier, ICompanyRevision revision, IDesignDeskReader reader, IDeskWorker worker)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _copier = copier ?? throw new ArgumentNullException(nameof(copier));
            _revision = revision ?? throw new ArgumentNullException(nameof(revision));
            _reader = reader ?? throw new ArgumentNullException(nameof(reader));
            _worker = worker ?? throw new ArgumentNullException(nameof(worker));
        }

        public SheetOptions Options { get; private set; }
        public DeskReading Reading { get; private set; }
        public DeskProposals Proposals { get; private set; }
        public int Version { get; private set; }
        public double LongestAskMilliseconds { get; private set; }

        public void Ask(DeskQuestion question)
        {
            _wanted = question ?? throw new ArgumentNullException(nameof(question));
            if (!_reading)
            {
                Read();
            }
        }

        public void AskProposals(DeskQuestion question)
        {
            _wantedProposals = question ?? throw new ArgumentNullException(nameof(question));
            if (!_proposing)
            {
                Propose();
            }
        }

        void Read()
        {
            var clock = Stopwatch.StartNew();
            DeskQuestion question = _wanted;
            _wanted = null;
            _reading = true;
            int revision = _revision.Revision;
            CompanyState state = Copy(revision);
            bool withOptions = Options == null;
            DesignSheet sheet = question.Sheet.Copy();
            _worker.Run(() => new Answer
            {
                Readout = _reader.Draft(state, question.DesignId, sheet, question.Target),
                Options = withOptions ? _reader.Options() : null,
            }, (read, milliseconds) =>
            {
                _reading = false;
                Options = read.Options ?? Options;
                Reading = new DeskReading(question.DesignId, sheet, question.TargetJobId, revision, read.Readout, milliseconds);
                Version++;
                if (_wanted != null)
                {
                    Read();
                }
            }, () =>
            {
                // The reading threw (logged by the worker): the desk keeps its last one, and the next question is read (gate-4 A-S4).
                _reading = false;
                if (_wanted != null)
                {
                    Read();
                }
            });
            Asked(clock);
        }

        void Propose()
        {
            var clock = Stopwatch.StartNew();
            DeskQuestion question = _wantedProposals;
            _wantedProposals = null;
            if (question.Target == null)
            {
                Proposals = new DeskProposals(question.Key, question.DesignId, question.TargetJobId, _revision.Revision, Array.Empty<DesignProposal>(), 0);
                Version++;
                return;
            }

            _proposing = true;
            int revision = _revision.Revision;
            CompanyState state = Copy(revision);
            _worker.Run(() => _reader.Proposals(state, question.DesignId, question.Target), (proposals, milliseconds) =>
            {
                _proposing = false;
                Proposals = new DeskProposals(question.Key, question.DesignId, question.TargetJobId, revision, proposals, milliseconds);
                Version++;
                if (_wantedProposals != null)
                {
                    Propose();
                }
            }, () =>
            {
                // The search threw: an empty answer for its question (the desk stops waiting for her), and the next one is taken up.
                _proposing = false;
                Proposals = new DeskProposals(question.Key, question.DesignId, question.TargetJobId, revision, Array.Empty<DesignProposal>(), 0);
                Version++;
                if (_wantedProposals != null)
                {
                    Propose();
                }
            });
            Asked(clock);
        }

        /// <summary>
        /// The company as it stands, copied on the main thread (the copier is not the worker's to share) — once per revision: the desk's
        /// thread only reads it, so every question of one revision reads the same copy.
        /// </summary>
        CompanyState Copy(int revision)
        {
            if (_copy == null || _copyRevision != revision)
            {
                _copy = _copier.Copy(_source.Current);
                _copyRevision = revision;
            }

            return _copy;
        }

        void Asked(Stopwatch clock)
        {
            double milliseconds = clock.Elapsed.TotalMilliseconds;
            if (milliseconds > LongestAskMilliseconds)
            {
                LongestAskMilliseconds = milliseconds;
            }
        }

        sealed class Answer
        {
            public DraftReadout Readout;
            public SheetOptions Options;
        }
    }
}
