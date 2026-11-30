using System;
using System.Collections.Generic;
using Spatium.Company.Commands;
using Spatium.Company.Definitions;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Proving;
using Spatium.Gameplay.Company.Session;
using Spatium.Services.Input;
using Spatium.UI.Formatting;
using VContainer.Unity;

namespace Spatium.UI.Company
{
    /// <summary>The company's read models the Board shows, as one dependency (the scenario's definitions for names only).</summary>
    public sealed class BoardReaders
    {
        public BoardReaders(ICompanyOverviewReader overview, IFactoryAndPadReader factory, IJobsBoardReader jobs, IManifestReader manifest, IEventsReader events,
            ITimelineReader timeline, BoardNames names)
        {
            Overview = overview;
            Factory = factory;
            Jobs = jobs;
            Manifest = manifest;
            Events = events;
            Timeline = timeline;
            Names = names;
        }

        public ICompanyOverviewReader Overview { get; }
        public IFactoryAndPadReader Factory { get; }
        public IJobsBoardReader Jobs { get; }
        public IManifestReader Manifest { get; }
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

    /// <summary>What moves under the Board without a decision of the player's: the halt, the proof under way, the revision, the screen that is up.</summary>
    public sealed class BoardLive
    {
        public BoardLive(IYearRunReader run, IProofActivityReader proofs, ICompanyRevision revision, ICompanyScreenReader screens)
        {
            Run = run;
            Proofs = proofs;
            Revision = revision;
            Screens = screens;
        }

        public IYearRunReader Run { get; }
        public IProofActivityReader Proofs { get; }
        public ICompanyRevision Revision { get; }
        public ICompanyScreenReader Screens { get; }
    }

    /// <summary>What the Board can do: the company's commands, the moves between screens, the way out.</summary>
    public sealed class BoardActions
    {
        public BoardActions(ICompanyCommands commands, ICompanyFlow flow, ICompanyExit exit, Spatium.Gameplay.Company.Watch.IWatchDesk watch)
        {
            Watch = watch;
            Commands = commands;
            Flow = flow;
            Exit = exit;
        }

        public ICompanyCommands Commands { get; }
        public ICompanyFlow Flow { get; }
        public ICompanyExit Exit { get; }

        /// <summary>The go for a flight: a first flight is watched before it is booked.</summary>
        public Spatium.Gameplay.Company.Watch.IWatchDesk Watch { get; }
    }

    /// <summary>The Board's commands for scripted runs (captures, tests): what its keys and buttons do.</summary>
    public interface IBoardCommands
    {
        /// <summary>Enter.</summary>
        void Run();

        void Sign(string jobId);

        void Go(string manifestEntryId);
    }

}
