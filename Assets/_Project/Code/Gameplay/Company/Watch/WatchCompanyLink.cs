using System;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Gameplay.Company.Session;

namespace Spatium.Gameplay.Company.Watch
{
    /// <summary>
    /// What the launch scene of a watched flight takes from the company scene (S8 T6), as one object the company's scope builds: the
    /// watch desk, the proofs' stream, the company's commands and overview, its calendar, and the watch's own calendar and tunables.
    /// The Watch scope is a child of the company's, and a child scope that asks for a parent's scoped service is given a <i>new</i> one
    /// of its own (VContainer's rule) — a second, empty company. So the child takes this one link, registered for the company scope's
    /// whole life, and registers its members as the instances they are.
    /// </summary>
    public sealed class WatchCompanyLink
    {
        public WatchCompanyLink(IWatchDesk desk, IProofActivityReader proofs, ICompanyCommands commands, ICompanyOverviewReader overview, ICompanyCalendar companyCalendar,
            IWatchCalendar calendar, WatchSettings settings)
        {
            Desk = desk ?? throw new ArgumentNullException(nameof(desk));
            Proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
            Overview = overview ?? throw new ArgumentNullException(nameof(overview));
            CompanyCalendar = companyCalendar ?? throw new ArgumentNullException(nameof(companyCalendar));
            Calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public IWatchDesk Desk { get; }
        public IProofActivityReader Proofs { get; }
        public ICompanyCommands Commands { get; }
        public ICompanyOverviewReader Overview { get; }
        public ICompanyCalendar CompanyCalendar { get; }
        public IWatchCalendar Calendar { get; }
        public WatchSettings Settings { get; }
    }
}
