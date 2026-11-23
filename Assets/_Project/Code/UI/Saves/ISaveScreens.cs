using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Meta.Saves;

namespace Spatium.UI.Saves
{
    /// <summary>
    /// A page over a menu (the save and settings screens, living-vehicle UX §11.3, §12): modal while open. Its owner — the flight menu, the
    /// entry screen — gives it <c>Esc</c> first (<see cref="TryStepBack"/>), so one press closes one layer.
    /// </summary>
    public interface IMenuPage
    {
        bool IsOpen { get; }

        /// <summary>Steps back one layer (a question, then the page); false when the page was not open.</summary>
        bool TryStepBack();

        /// <summary>One frame: binds once, follows its data and reads its keys while open.</summary>
        void Present();
    }

    /// <summary>What the save screen opens as.</summary>
    public enum SaveScreenMode
    {
        Load = 0,
        Save = 1,
    }

    /// <summary>The save / load screen (UX §11.3), for the menus that open it and for the keys that hand it a failure.</summary>
    public interface ISaveScreens : IMenuPage
    {
        void Open(SaveScreenMode mode);

        /// <summary>Opens LOAD on <paramref name="entry"/> with <paramref name="result"/>'s failure in the exact words (UX §11.4) — after <c>F9</c>.</summary>
        void ShowLoadFailure(SaveEntry entry, FlightLoadResult result);

        /// <summary>As <see cref="ShowLoadFailure"/> for the save a session was started from: closing it leaves the session for the entry screen.</summary>
        void ShowResumeFailure(SaveEntry entry, FlightLoadResult result);
    }

    /// <summary>The save screen's verbs as commands (its keys and clicks, and scripted runs, press them the same way).</summary>
    public interface ISaveScreenCommands
    {
        /// <summary>Selects the save <paramref name="slotId"/> in the list (a named save fills the name in SAVE).</summary>
        void Select(string slotId);

        /// <summary>The filter: every flight's saves, or this flight's.</summary>
        void ShowAll(bool all);

        /// <summary>Types <paramref name="name"/> into the name field (SAVE).</summary>
        void SetName(string name);

        /// <summary><c>Enter</c>: load the selection (LOAD) or save under the name (SAVE).</summary>
        void Commit();

        /// <summary><c>Del</c>: asks to delete the selection.</summary>
        void Delete();

        /// <summary>The message's first button (Overwrite, Delete, Load anyway, Close).</summary>
        void AnswerPrimary();

        /// <summary>The message's second button (Cancel, Close).</summary>
        void AnswerSecondary();

        /// <summary>The message shown now; empty when none (for logs).</summary>
        string Message { get; }
    }

    /// <summary>
    /// What the save screen does in its scene (S6 T6b): in flight it loads into the flight and saves it; on the entry screen it starts a session
    /// from the save and saves nothing.
    /// </summary>
    public interface ISaveScreenHost
    {
        /// <summary>The flight in progress (the "This flight" filter); empty when there is none (the entry screen: every save, no SAVE).</summary>
        string FlightId { get; }

        /// <summary>Loads <paramref name="entry"/>; a failure is the loader's typed result.</summary>
        UniTask<FlightLoadResult> LoadAsync(SaveEntry entry, ContentPolicy policy, CancellationToken cancellationToken);

        /// <summary>After a load the screen closed itself (in flight the menu follows any load on its own, leaving the flight paused).</summary>
        void Loaded();

        /// <summary>A session's own save failed to load and the player closed the message: back to the entry screen.</summary>
        void Abandon();
    }

    /// <summary>The save services the screens and keys use, as one dependency.</summary>
    public sealed class SaveServices
    {
        public SaveServices(IFlightSaver saver, ISaveCatalogue catalogue, IFlightLoader loader, IFlightIdentity flight)
        {
            Saver = saver;
            Catalogue = catalogue;
            Loader = loader;
            Flight = flight;
        }

        public IFlightSaver Saver { get; }
        public ISaveCatalogue Catalogue { get; }
        public IFlightLoader Loader { get; }
        public IFlightIdentity Flight { get; }
    }
}
