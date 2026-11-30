using System;
using Spatium.Company.Session;
using Spatium.Company.State;

namespace Spatium.Gameplay.Company.Board
{
    /// <summary>
    /// The Board's teaching cues (year-one UX §1.2): which is up. One for now — the opening cue, the factory and who the rival is, on
    /// a new company's first arrival on the Board — dismissed by doing what it names (opening Jobs).
    /// </summary>
    public interface IBoardCues
    {
        /// <summary>True while the opening cue is up: the year's first month, no job signed or passed over yet, and Jobs not opened in this sitting.</summary>
        bool Opening { get; }

        /// <summary>The player did what the opening cue names: it does not come back.</summary>
        void DismissOpening();
    }

    public sealed class BoardCues : IBoardCues
    {
        readonly ICompanyStateSource _source;
        bool _dismissed;

        public BoardCues(ICompanyStateSource source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
        }

        public bool Opening
        {
            get
            {
                CompanyState state = _source.Current;
                if (_dismissed || state == null || state.Month != 0)
                {
                    return false;
                }

                foreach (JobState job in state.Jobs)
                {
                    if (job.Declined || (job.Status != JobStatus.Hidden && job.Status != JobStatus.Open))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        public void DismissOpening() => _dismissed = true;
    }
}
