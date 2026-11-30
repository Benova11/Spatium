using System.Collections.Generic;

namespace Spatium.UI.Company
{
    // What the presenters hand the company's views (S8 T4): words and tones only — the read models' numbers already formatted.

    /// <summary>How a mark on a strip of days is drawn: yours ●, the rival's ▲ on the line's other side, a deadline amber ◆, a flight lost red ✕, a tick with its date.</summary>
    public enum CalendarMarkKind
    {
        Yours = 0,
        Rival = 1,
        Due = 2,
        Tick = 3,
        Lost = 4,
    }

    /// <summary>A mark on the calendar strip: its key (stable while the thing it marks is), where along the strip (0 = today, 1 = its far end) and its words.</summary>
    public readonly struct CalendarMark
    {
        public CalendarMark(string key, float position, string label, CalendarMarkKind kind)
        {
            Key = key;
            Position = position;
            Label = label;
            Kind = kind;
        }

        public string Key { get; }
        public float Position { get; }
        public string Label { get; }
        public CalendarMarkKind Kind { get; }
    }

    /// <summary>A Manifest row: its words, its status words, and what may be done with it.</summary>
    public readonly struct ManifestLine
    {
        public ManifestLine(string entryId, string text, string status, bool firstFlight, bool offersGo, bool held, string late)
        {
            Late = late ?? string.Empty;
            EntryId = entryId;
            Text = text;
            Status = status;
            FirstFlight = firstFlight;
            OffersGo = offersGo;
            Held = held;
        }

        public string EntryId { get; }
        public string Text { get; }
        public string Status { get; }
        public bool FirstFlight { get; }
        public bool OffersGo { get; }
        public bool Held { get; }

        /// <summary>The amber line of a flight planned after a deadline it carries ("flies 1 Sep · due 31 Jul"); empty when in time.</summary>
        public string Late { get; }
    }

    /// <summary>A tone with its shape (no colour-only meaning: UX §13.5): ✓ fits, ◆ marginal, ✕ short, ▲ the rival's, ● yours.</summary>
    public enum Tone
    {
        Plain = 0,
        Fits = 1,
        Marginal = 2,
        Short = 3,
        Rival = 4,
        Yours = 5,
    }

    /// <summary>How a job stands, as its card is drawn.</summary>
    public enum JobCardState
    {
        Open = 0,
        Signed = 1,
        Rival = 2,
    }

    /// <summary>A job card's words (UX §3).</summary>
    public sealed class JobCard
    {
        public JobCard(string jobId, JobCardState state, string heading, string title, string tag, IReadOnlyList<string> lines, string rival, Tone rivalTone, string fit,
            Tone fitTone, bool offersDecline, string late, string advice)
        {
            Late = late ?? string.Empty;
            Advice = advice ?? string.Empty;
            JobId = jobId;
            State = state;
            Heading = heading;
            Title = title;
            Tag = tag;
            Lines = lines;
            Rival = rival;
            RivalTone = rivalTone;
            Fit = fit;
            FitTone = fitTone;
            OffersDecline = offersDecline;
        }

        public string JobId { get; }
        public JobCardState State { get; }
        public string Heading { get; }
        public string Title { get; }

        /// <summary>Its state in a word beside the title ("SIGNED · on a flight"); empty while open.</summary>
        public string Tag { get; }

        public IReadOnlyList<string> Lines { get; }

        /// <summary>The rival's line (its bid date, or that it has the job); empty for none. Amber with ◆ when the bid is near.</summary>
        public string Rival { get; }

        public Tone RivalTone { get; }
        public string Fit { get; }
        public Tone FitTone { get; }

        /// <summary>An open job that is not a prize: it can be taken or passed over.</summary>
        public bool OffersDecline { get; }

        /// <summary>A signed job whose flight is planned after its deadline: both dates, amber ◆; empty otherwise.</summary>
        public string Late { get; }

        /// <summary>What to do about a job the rocket cannot fly yet; empty otherwise.</summary>
        public string Advice { get; }
    }

    /// <summary>An open question's words and its answers' buttons, in the model's order.</summary>
    public sealed class QuestionCard
    {
        public QuestionCard(string questionId, string text, IReadOnlyList<string> answers)
        {
            QuestionId = questionId;
            Text = text;
            Answers = answers;
        }

        public string QuestionId { get; }
        public string Text { get; }
        public IReadOnlyList<string> Answers { get; }
    }

    /// <summary>A notification (UX §2.4): whose it is, and what happened.</summary>
    public readonly struct NoticeCard
    {
        public NoticeCard(string key, Tone tone, string who, string text)
        {
            Key = key;
            Tone = tone;
            Who = who;
            Text = text;
        }

        public string Key { get; }
        public Tone Tone { get; }
        public string Who { get; }
        public string Text { get; }
    }

    /// <summary>A line of a list with the key it is kept by and its tone (a flight delivered ✓ or lost ✕, the rival's ▲).</summary>
    public readonly struct TonedKeyedLine
    {
        public TonedKeyedLine(string key, Tone tone, string text)
        {
            Key = key;
            Tone = tone;
            Text = text;
        }

        public string Key { get; }
        public Tone Tone { get; }
        public string Text { get; }
    }

    /// <summary>A name and its value, a row of a card.</summary>
    public readonly struct CardRow
    {
        public CardRow(string name, string value)
        {
            Name = name;
            Value = value;
        }

        public string Name { get; }
        public string Value { get; }
    }

    /// <summary>The card of what is selected on the map (UX §2.3).</summary>
    public sealed class AssetCard
    {
        public AssetCard(string title, string owner, Tone tone, IReadOnlyList<CardRow> rows)
        {
            Title = title;
            Owner = owner;
            Tone = tone;
            Rows = rows;
        }

        public string Title { get; }
        public string Owner { get; }
        public Tone Tone { get; }
        public IReadOnlyList<CardRow> Rows { get; }
    }
}
