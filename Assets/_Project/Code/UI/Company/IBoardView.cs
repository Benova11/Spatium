using System;
using System.Collections.Generic;
using Spatium.Gameplay.Company.Board;

namespace Spatium.UI.Company
{
    /// <summary>The Board's fixed words, set once.</summary>
    public sealed class BoardLabels
    {
        public string TabBoard, TabJobs, TabDesign, TabRecord, TabMenu, Questions, News, NewsPanel, Next, Now, LegendYours, LegendRival, LegendScale, Close;
    }

    /// <summary>A line of a list with the key it is kept by.</summary>
    public readonly struct KeyedLine
    {
        public KeyedLine(string key, string text)
        {
            Key = key;
            Text = text;
        }

        public string Key { get; }
        public string Text { get; }
    }

    /// <summary>
    /// The Board as its presenter sees it (rules §6: a passive view behind a contract; year-one UX §2): the presenter's words in, the
    /// player's choices out as events. <see cref="BoardView"/> is the UI Toolkit one. Lists are kept by key — a call re-words what is
    /// still there and builds only what is new.
    /// </summary>
    public interface IBoardView
    {
        /// <summary>Run pressed (the calendar chip's button; Enter is the presenter's).</summary>
        event Action RunClicked;

        /// <summary>A tab pressed: 0 Board, 1 Jobs, 2 Design, 3 Record, 4 the menu.</summary>
        event Action<int> TabClicked;

        /// <summary>A question answered: its id and the answer's index among those shown.</summary>
        event Action<string, int> AnswerClicked;

        /// <summary>A marker on the map clicked (its key), or the empty map (an empty key).</summary>
        event Action<string> AssetPicked;

        /// <summary>The news wire's line clicked: its panel opens or closes.</summary>
        event Action NewsClicked;

        /// <summary>The pointer came over one of a question's answers: its id and the answer's index.</summary>
        event Action<string, int> AnswerHovered;

        /// <summary>The opening cue's button.</summary>
        event Action CueClicked;

        /// <summary>True once the view's tree is built and bound; until then nothing else may be called.</summary>
        bool TryBind();

        void SetLabels(BoardLabels labels);

        /// <summary>How the map is seen (rad, Earth radii), once.</summary>
        void SetMapLook(float viewElevation, float sunOffset, float nearestEdge, float furthestEdge);

        void SetTopBar(string company, string cash, string net, string rockets, string pad);

        /// <summary>The date on screen (it moves by itself while time runs).</summary>
        void SetDate(string date);

        /// <summary>The stop on screen: its title, a line an event, the hint; <paramref name="waits"/> draws it in the accent.</summary>
        void SetHalt(string title, IReadOnlyList<KeyedLine> lines, string hint, bool waits);

        void SetQuestions(IReadOnlyList<QuestionCard> questions);

        /// <summary>The teaching cue, the first card of the column: who speaks, the lines, its button's words. An empty <paramref name="who"/> hides it.</summary>
        void SetCue(string who, IReadOnlyList<KeyedLine> lines, string button);

        /// <summary>Why the last action was refused, in the rules' words; empty clears it.</summary>
        void SetRefusal(string text);

        /// <summary>The notifications, newest first (UX §2.4).</summary>
        void SetNotices(IReadOnlyList<NoticeCard> notices);

        /// <summary>The proof under way, one line; empty hides it.</summary>
        void SetProof(string text);

        /// <summary>The news wire's line.</summary>
        void SetNews(string line);

        /// <summary>The wire's panel: its items, newest first, and whether it is open.</summary>
        void SetNewsPanel(IReadOnlyList<KeyedLine> lines, bool shown);

        /// <summary>The calendar chip: what is next (or what time is running to), its button's words, and whether time is running.</summary>
        void SetRun(string next, string button, bool running);

        void SetCalendar(IReadOnlyList<CalendarMark> marks);

        /// <summary>While time runs: how far the screen is behind the company's day, as a share of the strip (0 at rest).</summary>
        void SetCalendarShift(float fraction);

        /// <summary>The map on a day: a name an asset (the map's order), the launch site's name, and the rival's line under it (empty for none).</summary>
        void SetMap(BoardMapView map, IReadOnlyList<string> names, string siteName, string rivalLine);

        /// <summary>While time runs the map's markers go and only the orbits stay.</summary>
        void SetMapRunning(bool running);

        /// <summary>What is selected on the map, and its card.</summary>
        void SetCard(string selectedKey, AssetCard card);

        /// <summary>Nothing is selected: the card closes.</summary>
        void ClearCard();

        /// <summary>Which tab is lit (0 Board, 1 Jobs, 2 Design, 3 Record).</summary>
        void SetScreen(int tab);

        /// <summary>The whole Board, top bar and all: off while a flight is watched (UX §1.1: Watch hides it).</summary>
        void SetShown(bool shown);
    }

    /// <summary>
    /// The Board's two short lists — the open jobs and the next flights — as the Jobs presenter sees them (it owns the jobs and the
    /// Manifest wherever they show; the Jobs screen holds them whole).
    /// </summary>
    public interface IBoardListsView
    {
        /// <summary>A first flight given its go: its Manifest entry.</summary>
        event Action<string> GoClicked;

        /// <summary>The open jobs' button: the Jobs screen.</summary>
        event Action JobsClicked;

        void SetListLabels(string flights, string go, string openJobs);

        void SetOpenJobs(string title, IReadOnlyList<KeyedLine> lines);

        void SetNextFlights(IReadOnlyList<ManifestLine> rows, string none);

        /// <summary>The status words of one row of the list last set, re-worded in place (a rehearsal landed). A row that is not there is ignored.</summary>
        void SetNextFlightStatus(int row, string status);
    }
}
