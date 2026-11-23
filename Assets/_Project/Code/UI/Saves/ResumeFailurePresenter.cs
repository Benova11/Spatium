using Spatium.Gameplay.Session;
using Spatium.Meta.Saves;
using Spatium.UI.Hud;

namespace Spatium.UI.Saves
{
    /// <summary>How the load a session was started from went (S6 T6b): null failure when it loaded (or the session started on the pad).</summary>
    public interface IResumeOutcome
    {
        /// <summary>The load's failure; null when none failed.</summary>
        FlightLoadResult Failure { get; }

        /// <summary>The save it tried to load (as listed; a damaged entry when the list does not know it).</summary>
        SaveEntry Entry { get; }
    }

    /// <summary>
    /// A session from a save that could not load it (S6 T6b): at its first frame the flight menu opens (paused) with the load screen on the
    /// save and the failure in UX §11.4's words — <c>Load anyway</c> where the content changed, else closing it returns to the entry screen.
    /// </summary>
    public sealed class ResumeFailurePresenter : IFramePresenter
    {
        readonly IResumeOutcome _outcome;
        readonly IFlightMenu _menu;
        readonly ISaveScreens _screens;
        bool _done;

        public ResumeFailurePresenter(IResumeOutcome outcome, IFlightMenu menu, ISaveScreens screens)
        {
            _outcome = outcome;
            _menu = menu;
            _screens = screens;
        }

        public void Present(float frameSeconds)
        {
            if (_done)
            {
                return;
            }

            if (_outcome.Failure == null)
            {
                _done = true;
                return;
            }

            _menu.Open();
            if (_menu.IsOpen)
            {
                _done = true;
                _screens.ShowResumeFailure(_outcome.Entry, _outcome.Failure);
            }
        }
    }
}
