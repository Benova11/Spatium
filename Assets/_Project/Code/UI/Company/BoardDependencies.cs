using Spatium.Company.Definitions;
using Spatium.Company.Reading;
using Spatium.Company.Session;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Board;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Company
{
    /// <summary>The read models the Board shows, as one dependency.</summary>
    public sealed class BoardReaders
    {
        public BoardReaders(ICompanyOverviewReader overview, IFactoryAndPadReader factory, IEventsReader events, ITimelineReader timeline, BoardNames names)
        {
            Overview = overview;
            Factory = factory;
            Events = events;
            Timeline = timeline;
            Names = names;
        }

        public ICompanyOverviewReader Overview { get; }
        public IFactoryAndPadReader Factory { get; }
        public IEventsReader Events { get; }
        public ITimelineReader Timeline { get; }
        public BoardNames Names { get; }
    }

    /// <summary>The company's number formatter, the Record's summary and the names of things by id (definitions: immutable data).</summary>
    public sealed class BoardNames
    {
        readonly ScenarioDefinition _scenario;

        public BoardNames(ScenarioDefinition scenario, ICompanyFormatter format, IRecordReader record, IDesignDeskReader desk)
        {
            Desk = desk;
            _scenario = scenario;
            Format = format;
            Record = record;
        }

        /// <summary>The company screens' numbers as words (money, tonnes, m/s, dates): shared with the design desk.</summary>
        public ICompanyFormatter Format { get; }

        public IRecordReader Record { get; }

        public string ChiefEngineer => _scenario.Names.ChiefEngineer;

        public string RivalShortName => _scenario.Names.RivalShortName;

        public string Fairing(string id) => _scenario.HasFairing(id) ? _scenario.Fairing(id).Name : id;

        /// <summary>The designs (their names: a proof names its design by id).</summary>
        public IDesignDeskReader Desk { get; }

        public string Destination(string id) => _scenario.Destination(id).Name;

        public string Engine(string id) => _scenario.HasEngine(id) ? _scenario.Engine(id).Name : id;

        public string Job(string id) => _scenario.Job(id).Name;
    }

    /// <summary>
    /// What moves under the company's screens without a decision of the player's: the halt, the proof under way, the revision, the
    /// screen that is up, and time as it is shown running.
    /// </summary>
    public sealed class BoardLive
    {
        public BoardLive(IYearRunReader run, IProofActivityReader proofs, ICompanyRevision revision, ICompanyScreenReader screens, ITimeRunReader time)
        {
            Run = run;
            Proofs = proofs;
            Revision = revision;
            Screens = screens;
            Time = time;
        }

        public IYearRunReader Run { get; }
        public IProofActivityReader Proofs { get; }
        public ICompanyRevision Revision { get; }
        public ICompanyScreenReader Screens { get; }
        public ITimeRunReader Time { get; }
    }

    /// <summary>What the Board can do: let time run and stop it, answer a question, move between screens, leave.</summary>
    public sealed class BoardActions
    {
        public BoardActions(ITimeRun time, ICompanyCommands commands, ICompanyFlow flow, ICompanyExit exit)
        {
            Time = time;
            Commands = commands;
            Flow = flow;
            Exit = exit;
        }

        public ITimeRun Time { get; }
        public ICompanyCommands Commands { get; }
        public ICompanyFlow Flow { get; }
        public ICompanyExit Exit { get; }
    }

    /// <summary>The Board's commands for scripted runs (captures, tests): what its keys and clicks do.</summary>
    public interface IBoardCommands
    {
        /// <summary>Enter: past the halt on screen, or time to the next stop — or, while time runs, stop it.</summary>
        void Run();

        /// <summary>Space: stops time running.</summary>
        void StopRun();

        /// <summary>A marker on the map clicked (its key), or the empty map (an empty key).</summary>
        void Select(string assetKey);

        /// <summary>The news wire clicked: its panel opens or closes.</summary>
        void ToggleNews();
    }
}
