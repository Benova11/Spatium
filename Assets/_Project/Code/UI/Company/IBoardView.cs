using System;
using System.Collections.Generic;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The Board as its presenter sees it (rules §6: a passive view behind a contract; gate-4 A-S8): the presenter's words in, the
    /// player's choices out as events. <see cref="BoardView"/> is the UI Toolkit one; a test's records what it was told.
    /// </summary>
    public interface IBoardView
    {
        /// <summary>Run pressed (the calendar chip's button; Enter is the presenter's).</summary>
        event Action RunClicked;

        /// <summary>A tab pressed: 0 Board, 1 Design, 2 Record, 3 the menu.</summary>
        event Action<int> TabClicked;

        /// <summary>A first flight given its go: its Manifest entry.</summary>
        event Action<string> GoClicked;

        event Action<string> SignClicked;
        event Action<string> DeclineClicked;

        /// <summary>A question answered: its id and the answer's index among those shown.</summary>
        event Action<string, int> AnswerClicked;

        /// <summary>True once the view's tree is built and bound; until then nothing else may be called.</summary>
        bool TryBind();

        /// <summary>The fixed labels, once.</summary>
        void SetLabels(string tabBoard, string tabDesign, string tabRecord, string tabMenu, string manifest, string jobs, string questions, string news, string next,
            string run);

        /// <summary>The words of the buttons the lists build.</summary>
        void SetButtonLabels(string go, string sign, string decline);

        void SetTopBar(string company, string cash, string net, string rockets, string pad, string date);

        void SetHalt(string title, IReadOnlyList<string> lines, string hint, bool waits);

        void SetQuestions(IReadOnlyList<QuestionCard> questions);

        /// <summary>Why the last action was refused, in the rules' words; empty clears it.</summary>
        void SetRefusal(string text);

        /// <summary>The Manifest's rows, built anew; <paramref name="none"/> stands in an empty list.</summary>
        void SetManifest(IReadOnlyList<ManifestLine> rows, string none);

        /// <summary>
        /// The status words of one row of the list last set, re-worded in place (a rehearsal landed: the list is not built again —
        /// gate-4 A-S5). A row that is not there is ignored.
        /// </summary>
        void SetManifestStatus(int row, string status);

        /// <summary>The proof under way, one line; empty hides it.</summary>
        void SetProof(string text);

        void SetJobs(IReadOnlyList<JobCard> jobs, string none);

        void SetNews(string line);

        void SetNext(string line);

        void SetCalendar(IReadOnlyList<CalendarMark> marks);

        /// <summary>Which tab is lit, and the placeholder over the Board (hidden when its title is empty).</summary>
        void SetScreen(int tab, string placeholderTitle, string placeholderBody);

        /// <summary>The whole Board, top bar and all: off while a flight is watched (UX §1.1: Watch hides it).</summary>
        void SetShown(bool shown);
    }
}
