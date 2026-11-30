using System.Collections.Generic;

namespace Spatium.Gameplay.Company.Playtest
{
    // What the company's screens report of a playtest session (year-one UX §11; S8 T7): facts only, each through the small interface
    // its reporter needs. None of them words an event, measures a time or judges what a hesitation is — PlaytestRecorder does that.

    /// <summary>What a choice put before the player is about.</summary>
    public enum DecisionKind
    {
        /// <summary>A job's card: take it, decline it, or open the design desk on it.</summary>
        Sign = 0,
        Proposal = 1,
        Prove = 2,
        Build = 3,
        ManifestOrder = 4,

        /// <summary>A question that stops the year (an engine grounded, the rival's price cut).</summary>
        Question = 5,

        /// <summary>A first flight's go, offered by the stop that says it waits (with its fit and its odds).</summary>
        Go = 6,
    }

    /// <summary>A choice put before the player, the pointer over its options, and what was chosen.</summary>
    public interface IDecisionFacts
    {
        /// <summary>The choice is on screen with these options. Saying so again while it still is changes nothing.</summary>
        void Presented(string decisionId, DecisionKind kind, IReadOnlyList<string> options);

        /// <summary>The pointer came over one of its options.</summary>
        void Hovered(string decisionId, string option);

        /// <summary>The player chose. The choice stays on screen (a Manifest can be reordered again) until it is <see cref="Withdrawn"/>.</summary>
        void Made(string decisionId, string choice);

        /// <summary>The choice left the screen (its screen closed, or what it was about is gone).</summary>
        void Withdrawn(string decisionId);
    }

    /// <summary>How the design desk was reached.</summary>
    public enum DeskVia
    {
        Unknown = 0,

        /// <summary>The <c>D</c> key.</summary>
        Key = 1,

        /// <summary>The top bar's tab.</summary>
        Tab = 2,

        /// <summary>"Open design desk" on a job's card.</summary>
        JobCard = 3,

        /// <summary>"Open design desk" on a lost flight's result card.</summary>
        ResultCard = 4,
    }

    /// <summary>What happens at the design desk.</summary>
    public interface IDeskFacts
    {
        /// <summary>The desk is about to be opened this way (said just before the screen changes).</summary>
        void OpeningVia(DeskVia via);

        /// <summary>One of the chief engineer's proposals was put on the desk.</summary>
        void ProposalChosen(string tag);

        /// <summary>The player changed the sheet by hand.</summary>
        void SheetTuned();

        void ProveRun();

        void Built();
    }

    /// <summary>What may have pointed the player somewhere: a teaching cue shown, a refusal said.</summary>
    public interface IPromptFacts
    {
        void CueShown(string cueId);

        void Refused(string text);
    }

    /// <summary>Where a first flight's go was given.</summary>
    public enum FlightOfferVia
    {
        /// <summary>The new company's opening flight: it plays without asking.</summary>
        Start = 0,

        /// <summary>Enter on the stop that says it waits for its go.</summary>
        Stop = 1,

        /// <summary>The go on the Board's short list of flights.</summary>
        Card = 2,

        /// <summary>The go on its Manifest row (the Jobs screen).</summary>
        Manifest = 3,
    }

    /// <summary>A first flight put before the player to watch, and how much of it was watched.</summary>
    public interface IFlightWatchFacts
    {
        /// <summary>
        /// A first flight went to the pad to be watched. <paramref name="firstIndex"/> counts the year's first flights, the opening
        /// flight being 1.
        /// </summary>
        void Offered(int flightNumber, int firstIndex, FlightOfferVia via);

        /// <summary>
        /// The spectator left the flight: the seconds the flight itself was on screen (from the count to the result, not the wait on
        /// the pad), whether lift-off was seen, and whether it was left before its own end (skipped to the result).
        /// </summary>
        void Watched(int flightNumber, double secondsWatched, bool sawLiftOff, bool leftEarly);
    }

    /// <summary>What is asked of the Record at the year's end.</summary>
    public interface IRecordFacts
    {
        /// <summary>"Continue into year two" was pressed.</summary>
        void ContinueAsked();
    }

    /// <summary>The player's own words (F8).</summary>
    public interface INoteFacts
    {
        void Note(string text);
    }

    /// <summary>What a company screen reports while it is used, as one dependency: its choices, the way to the desk, cues and refusals.</summary>
    public sealed class ScreenFacts
    {
        public ScreenFacts(IDecisionFacts decisions, IDeskFacts desk, IPromptFacts prompts)
        {
            Decisions = decisions ?? throw new System.ArgumentNullException(nameof(decisions));
            Desk = desk ?? throw new System.ArgumentNullException(nameof(desk));
            Prompts = prompts ?? throw new System.ArgumentNullException(nameof(prompts));
        }

        public IDecisionFacts Decisions { get; }
        public IDeskFacts Desk { get; }
        public IPromptFacts Prompts { get; }
    }

    /// <summary>The playtest log's tunables, in one place (rules §9).</summary>
    public sealed class PlaytestSettings
    {
        public static readonly PlaytestSettings Default = new PlaytestSettings(10.0);

        public PlaytestSettings(double promptedWindowSeconds)
        {
            PromptedWindowSeconds = promptedWindowSeconds;
        }

        /// <summary>The design desk opened within this long of a refusal or a cue counts as prompted, s (UX §11: 10 s).</summary>
        public double PromptedWindowSeconds { get; }
    }
}
