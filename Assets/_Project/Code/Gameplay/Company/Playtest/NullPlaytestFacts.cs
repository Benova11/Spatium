using System.Collections.Generic;

namespace Spatium.Gameplay.Company.Playtest
{
    /// <summary>
    /// The screens' facts with nobody listening (a composition without a playtest recorder: a test's, a tool's): every report is taken
    /// and dropped, so no reporter ever asks whether anyone is there.
    /// </summary>
    public sealed class NullPlaytestFacts : IDecisionFacts, IDeskFacts, IPromptFacts, IFlightWatchFacts, IRecordFacts, INoteFacts
    {
        public void Presented(string decisionId, DecisionKind kind, IReadOnlyList<string> options)
        {
        }

        public void Hovered(string decisionId, string option)
        {
        }

        public void Made(string decisionId, string choice)
        {
        }

        public void Withdrawn(string decisionId)
        {
        }

        public void OpeningVia(DeskVia via)
        {
        }

        public void ProposalChosen(string tag)
        {
        }

        public void SheetTuned()
        {
        }

        public void ProveRun()
        {
        }

        public void Built()
        {
        }

        public void CueShown(string cueId)
        {
        }

        public void Refused(string text)
        {
        }

        public void Offered(int flightNumber, int firstIndex, FlightOfferVia via)
        {
        }

        public void Watched(int flightNumber, double secondsWatched, bool sawLiftOff, bool leftEarly)
        {
        }

        public void ContinueAsked()
        {
        }

        public void Note(string text)
        {
        }
    }
}
