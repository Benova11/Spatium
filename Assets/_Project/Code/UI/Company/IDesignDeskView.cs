using System;
using System.Collections.Generic;

namespace Spatium.UI.Company
{
    /// <summary>A choice on the sheet (an engine, a nose cover): its id, its words, whether it is the one chosen.</summary>
    public readonly struct DeskChip
    {
        public DeskChip(string id, string label, bool selected)
        {
            Id = id;
            Label = label;
            Selected = selected;
        }

        public string Id { get; }
        public string Label { get; }
        public bool Selected { get; }
    }

    /// <summary>A stepper's words: its value, the block-as-built's value struck through beside it (empty: unchanged), and which way it can still go.</summary>
    public readonly struct DeskStepper
    {
        public DeskStepper(string value, string was, bool canLess, bool canMore)
        {
            Value = value;
            Was = was;
            CanLess = canLess;
            CanMore = canMore;
        }

        public string Value { get; }
        public string Was { get; }
        public bool CanLess { get; }
        public bool CanMore { get; }
    }

    /// <summary>One stage's rows on the sheet.</summary>
    public sealed class DeskStage
    {
        public DeskStage(string heading, IReadOnlyList<DeskChip> engines, string engineNote, string qualifyEngineId, string qualifyLabel, DeskStepper count,
            DeskStepper tank)
        {
            Heading = heading;
            Engines = engines;
            EngineNote = engineNote;
            QualifyEngineId = qualifyEngineId;
            QualifyLabel = qualifyLabel;
            Count = count;
            Tank = tank;
        }

        public string Heading { get; }
        public IReadOnlyList<DeskChip> Engines { get; }

        /// <summary>What the chosen engine still needs (qualifying: its cost and time); empty for none.</summary>
        public string EngineNote { get; }

        /// <summary>The engine a Qualify button is offered for; empty for none.</summary>
        public string QualifyEngineId { get; }

        public string QualifyLabel { get; }
        public DeskStepper Count { get; }
        public DeskStepper Tank { get; }
    }

    /// <summary>The sheet, in words.</summary>
    public sealed class DeskSheet
    {
        public DeskSheet(string title, string sub, DeskStage booster, DeskStage upper, IReadOnlyList<DeskChip> nose, string cost, string costWas,
            string engineLinesNote, IReadOnlyList<string> engineLines, bool editable)
        {
            Title = title;
            Sub = sub;
            Booster = booster;
            Upper = upper;
            Nose = nose;
            Cost = cost;
            CostWas = costWas;
            EngineLinesNote = engineLinesNote;
            EngineLines = engineLines;
            Editable = editable;
        }

        public string Title { get; }
        public string Sub { get; }
        public DeskStage Booster { get; }
        public DeskStage Upper { get; }
        public IReadOnlyList<DeskChip> Nose { get; }
        public string Cost { get; }
        public string CostWas { get; }
        public string EngineLinesNote { get; }
        public IReadOnlyList<string> EngineLines { get; }

        /// <summary>False while the draft is being proven: the sheet is read, not changed.</summary>
        public bool Editable { get; }
    }

    /// <summary>How a line is toned (its words say the same: no colour-only meaning).</summary>
    public enum DeskTone
    {
        Plain = 0,
        Good = 1,
        Caution = 2,
        Bad = 3,
    }

    /// <summary>A destination's row of "what it carries": each cell's words, and the block-as-built's struck through beside them.</summary>
    public sealed class DeskPerformanceRow
    {
        public DeskPerformanceRow(string destination, string payload, string payloadWas, string change, DeskTone changeTone, string spare, string spareNote, string perKg,
            string perKgWas, string rival)
        {
            Destination = destination;
            Payload = payload;
            PayloadWas = payloadWas;
            Change = change;
            ChangeTone = changeTone;
            Spare = spare;
            SpareNote = spareNote;
            PerKg = perKg;
            PerKgWas = perKgWas;
            Rival = rival;
        }

        public string Destination { get; }
        public string Payload { get; }
        public string PayloadWas { get; }
        public string Change { get; }
        public DeskTone ChangeTone { get; }
        public string Spare { get; }

        /// <summary>The load the speed to spare is with, under it; empty for none.</summary>
        public string SpareNote { get; }
        public string PerKg { get; }
        public string PerKgWas { get; }
        public string Rival { get; }
    }

    /// <summary>A label and its value, with the value's tone and the block-as-built's value struck through beside it (empty: none).</summary>
    public readonly struct DeskFact
    {
        public DeskFact(string label, string value, string was, DeskTone tone)
        {
            Label = label;
            Value = value;
            Was = was;
            Tone = tone;
        }

        public string Label { get; }
        public string Value { get; }
        public string Was { get; }
        public DeskTone Tone { get; }
    }

    /// <summary>What the draft carries, now.</summary>
    public sealed class DeskPerformance
    {
        public DeskPerformance(string title, IReadOnlyList<string> columns, IReadOnlyList<DeskPerformanceRow> rows, string footnote, IReadOnlyList<DeskFact> facts,
            bool stale)
        {
            Title = title;
            Columns = columns;
            Rows = rows;
            Footnote = footnote;
            Facts = facts;
            Stale = stale;
        }

        public string Title { get; }
        public IReadOnlyList<string> Columns { get; }
        public IReadOnlyList<DeskPerformanceRow> Rows { get; }
        public string Footnote { get; }
        public IReadOnlyList<DeskFact> Facts { get; }

        /// <summary>True for the moment the numbers are an older sheet's (the new ones are being read): drawn dimmed.</summary>
        public bool Stale { get; }
    }

    /// <summary>An open job as it stands on the draft.</summary>
    public readonly struct DeskJob
    {
        public DeskJob(string jobId, string text, string fit, DeskTone tone, bool target)
        {
            JobId = jobId;
            Text = text;
            Fit = fit;
            Tone = tone;
            Target = target;
        }

        public string JobId { get; }
        public string Text { get; }
        public string Fit { get; }
        public DeskTone Tone { get; }

        /// <summary>The job the desk is aimed at.</summary>
        public bool Target { get; }
    }

    /// <summary>One of the chief engineer's proposals, as a card.</summary>
    public readonly struct DeskProposalCard
    {
        public DeskProposalCard(string tag, string cost, string quote, bool onDesk, bool found)
        {
            Tag = tag;
            Cost = cost;
            Quote = quote;
            OnDesk = onDesk;
            Found = found;
        }

        public string Tag { get; }
        public string Cost { get; }
        public string Quote { get; }
        public bool OnDesk { get; }

        /// <summary>False when nothing fits the brief: the card says so and cannot be put on the desk.</summary>
        public bool Found { get; }
    }

    /// <summary>A rehearsal's row: which, what it tried, how it ended.</summary>
    public readonly struct DeskRehearsalRow
    {
        public DeskRehearsalRow(string name, string settings, string outcome, DeskTone tone, bool best)
        {
            Name = name;
            Settings = settings;
            Outcome = outcome;
            Tone = tone;
            Best = best;
        }

        public string Name { get; }
        public string Settings { get; }
        public string Outcome { get; }
        public DeskTone Tone { get; }
        public bool Best { get; }
    }

    /// <summary>The proof on the desk: while it flies, its rehearsals as they land; when it is in, the report.</summary>
    public sealed class DeskProofPanel
    {
        public DeskProofPanel(string title, IReadOnlyList<string> legs, IReadOnlyList<DeskRehearsalRow> rows, string progress, IReadOnlyList<DeskFact> report,
            DeskTone tone)
        {
            Title = title;
            Legs = legs;
            Rows = rows;
            Progress = progress;
            Report = report;
            Tone = tone;
        }

        public string Title { get; }

        /// <summary>A line per destination already flown.</summary>
        public IReadOnlyList<string> Legs { get; }

        public IReadOnlyList<DeskRehearsalRow> Rows { get; }

        /// <summary>The progress line: rehearsals flown of those planned, the best so far; empty when nothing flies.</summary>
        public string Progress { get; }

        /// <summary>The report's lines (the value column holds the sentence); empty while it flies.</summary>
        public IReadOnlyList<DeskFact> Report { get; }

        public DeskTone Tone { get; }
    }

    /// <summary>The desk's buttons.</summary>
    public sealed class DeskActions
    {
        public DeskActions(string prove, bool canProve, bool proving, string hint, string build, bool canBuild, string discard, bool canDiscard, string back)
        {
            Prove = prove;
            CanProve = canProve;
            Proving = proving;
            Hint = hint;
            Build = build;
            CanBuild = canBuild;
            Discard = discard;
            CanDiscard = canDiscard;
            Back = back;
        }

        /// <summary>The primary button's words: Prove, or — while a proof flies — stop it.</summary>
        public string Prove { get; }

        public bool CanProve { get; }

        /// <summary>True while a proof flies: the primary button stops it.</summary>
        public bool Proving { get; }

        public string Hint { get; }
        public string Build { get; }
        public bool CanBuild { get; }
        public string Discard { get; }
        public bool CanDiscard { get; }
        public string Back { get; }
    }

    /// <summary>
    /// The design desk as its presenter sees it (year-one UX §4; S8 T5): setters that take words, and the player's intents as events.
    /// Passive (rules §6) — <see cref="DesignDeskView"/> lays it out; a test's view records what it was told.
    /// </summary>
    public interface IDesignDeskView
    {
        /// <summary>False until the document's tree is built.</summary>
        bool TryBind();

        void SetVisible(bool visible);

        /// <summary>The sheet's fixed row names, once (the presenter's words).</summary>
        void SetLabels(string engine, string engines, string tankLength, string recovery, string throwAway, string bringBackLater, string noseCover, string cost,
            string engineLines);

        void SetSheet(DeskSheet sheet);

        /// <summary>The draft and, ghosted, the block as built (null: none), with the tallest rocket the sheet allows (m) and the caption under them.</summary>
        void SetSilhouette(RocketOutline draft, RocketOutline built, double tallestMetres, string caption);

        void SetPerformance(DeskPerformance performance);

        void SetJobs(string title, IReadOnlyList<DeskJob> jobs);

        /// <summary>The chief engineer's warning; empty hides it.</summary>
        void SetWarning(string text, DeskTone tone);

        /// <summary>The proposals: who, for what, the cards — or <paramref name="waiting"/> while she is at work (then no cards).</summary>
        void SetProposals(string heading, string target, IReadOnlyList<DeskProposalCard> cards, string waiting);

        /// <summary>The proof's panel; null hides it.</summary>
        void SetProof(DeskProofPanel panel);

        void SetActions(DeskActions actions);

        /// <summary>Why the last action was refused, or what it did; empty clears it.</summary>
        void SetMessage(string text, DeskTone tone);

        /// <summary>An engine chosen for a stage (0 = the booster).</summary>
        event Action<int, string> EngineChosen;

        /// <summary>A stage's engine count stepped by ±1.</summary>
        event Action<int, int> EnginesStepped;

        /// <summary>A stage's tank stepped by ±1.</summary>
        event Action<int, int> TankStepped;

        event Action<string> NoseChosen;
        event Action<string> QualifyClicked;
        event Action<string> JobChosen;
        event Action<int> ProposalChosen;

        /// <summary>The primary button: Prove, or stop the proof that flies.</summary>
        event Action ProveClicked;

        event Action BuildClicked;
        event Action DiscardClicked;
        event Action BackClicked;

        /// <summary>The pointer came over a proposal's card: its index.</summary>
        event Action<int> ProposalHovered;

        /// <summary>The pointer came over one of the desk's action buttons: which ("prove", "build", "discard").</summary>
        event Action<string> ActionHovered;
    }
}
