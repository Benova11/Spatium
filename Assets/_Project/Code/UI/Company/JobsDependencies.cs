using Spatium.Company.Reading;
using Spatium.Gameplay.Company.Desk;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Playtest;
using Spatium.Gameplay.Company.Session;
using Spatium.Gameplay.Company.Watch;

namespace Spatium.UI.Company
{
    /// <summary>The read models the jobs and the Manifest are worded from.</summary>
    public sealed class JobsReaders
    {
        public JobsReaders(IJobsBoardReader jobs, IManifestReader manifest, ICompanyOverviewReader overview, IFactoryAndPadReader factory, BoardNames names)
        {
            Jobs = jobs;
            Manifest = manifest;
            Overview = overview;
            Factory = factory;
            Names = names;
        }

        public IJobsBoardReader Jobs { get; }
        public IManifestReader Manifest { get; }
        public ICompanyOverviewReader Overview { get; }
        public IFactoryAndPadReader Factory { get; }
        public BoardNames Names { get; }
    }

    /// <summary>What the Jobs screen can do: the company's commands, a first flight's go, the moves between screens, the desk's target — and what it reports of its use.</summary>
    public sealed class JobsActions
    {
        public JobsActions(ICompanyCommands commands, IWatchDesk watch, ICompanyFlow flow, IDesignDesk desk, ScreenFacts facts)
        {
            Facts = facts;
            Commands = commands;
            Watch = watch;
            Flow = flow;
            Desk = desk;
        }

        public ICompanyCommands Commands { get; }
        public IWatchDesk Watch { get; }
        public ICompanyFlow Flow { get; }
        public IDesignDesk Desk { get; }
        public ScreenFacts Facts { get; }
    }

    /// <summary>The Jobs screen's commands for scripted runs (captures, tests): what its buttons do.</summary>
    public interface IJobsCommands
    {
        void Sign(string jobId);

        void Decline(string jobId);

        void Go(string manifestEntryId);
    }
}
