using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Session;
using Spatium.Meta.Saves;
using Spatium.Services.Input;
using Spatium.UI.Settings;
using VContainer.Unity;

namespace Spatium.UI.Saves
{
    /// <summary>
    /// The pages a menu opens (S6 T6b): the save / load screen and the settings screen, as one layer for the menu's <c>Esc</c> and the UI
    /// gate (modal while either is open). Settings open over the save screen never happens; settings step back first all the same.
    /// </summary>
    public sealed class MenuPages : IMenuPage
    {
        public MenuPages(ISaveScreens saves, ISettingsScreen settings)
        {
            Saves = saves;
            Settings = settings;
        }

        public ISaveScreens Saves { get; }
        public ISettingsScreen Settings { get; }

        public bool IsOpen => Saves.IsOpen || Settings.IsOpen;

        public bool TryStepBack() => Settings.TryStepBack() || Saves.TryStepBack();

        public void Present()
        {
            Saves.Present();
            Settings.Present();
        }
    }

    /// <summary>The pages in the sandbox's frame order (after the flight menu, which owns their <c>Esc</c>).</summary>
    public sealed class MenuPagesPresenter : IFramePresenter
    {
        readonly MenuPages _pages;

        public MenuPagesPresenter(MenuPages pages)
        {
            _pages = pages;
        }

        public void Present(float frameSeconds) => _pages.Present();
    }

    /// <summary>The pages on the entry screen: ticked, and <c>Esc</c> steps back a layer.</summary>
    public sealed class EntryPagesTicker : ITickable
    {
        readonly MenuPages _pages;
        readonly IMenuInput _input;

        public EntryPagesTicker(MenuPages pages, IMenuInput input)
        {
            _pages = pages;
            _input = input;
        }

        public void Tick()
        {
            bool open = _pages.IsOpen;
            _pages.Present();
            if (open && _input.Read().Back)
            {
                _pages.TryStepBack();
            }
        }
    }

    /// <summary>
    /// The save screen in flight (S6 T6b): loads into the flight (the flight menu closes on any load, leaving the flight paused: UX §11.2);
    /// a session whose own save failed to load leaves for the entry screen when the player closes the message.
    /// </summary>
    public sealed class FlightSaveHost : ISaveScreenHost
    {
        readonly SaveServices _saves;
        readonly ISessionCommands _session;

        public FlightSaveHost(SaveServices saves, ISessionCommands session)
        {
            _saves = saves;
            _session = session;
        }

        public string FlightId => _saves.Flight.FlightId;

        public UniTask<FlightLoadResult> LoadAsync(SaveEntry entry, ContentPolicy policy, CancellationToken cancellationToken) =>
            _saves.Loader.LoadAsync(entry.SlotId, policy, cancellationToken);

        public void Abandon() => _session.ExitToEntry();
    }

    /// <summary>
    /// The save screen on the entry screen (S6 T6b): a load starts a session from the save (CONTINUE's path); there is no flight to save. The
    /// load reports what the move did: entered (the entry scope is gone with the screen, so its await ends cancelled), or not — another scene
    /// change under way, the flow's guard — as <see cref="LoadFailure.Busy"/>. Whether the save itself loads is the sandbox's to say (its
    /// resume-failure message).
    /// </summary>
    public sealed class EntrySaveHost : ISaveScreenHost
    {
        readonly IEntryCommands _commands;

        public EntrySaveHost(IEntryCommands commands)
        {
            _commands = commands;
        }

        public string FlightId => string.Empty;

        public async UniTask<FlightLoadResult> LoadAsync(SaveEntry entry, ContentPolicy policy, CancellationToken cancellationToken)
        {
            bool entered = await _commands.ResumeAsync(entry.SlotId);
            cancellationToken.ThrowIfCancellationRequested();
            return entered ? FlightLoadResult.Loaded(entry, false, 0, null) : FlightLoadResult.Failed(LoadFailure.Busy);
        }

        public void Abandon()
        {
        }
    }
}
