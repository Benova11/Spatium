using System;
using System.Collections.Generic;
using Spatium.UI.Elements;
using UnityEngine.UIElements;

namespace Spatium.UI.Company
{
    // The rows the company's lists are made of (S8 T4). Each is built once for its key and re-worded in place after that; a button
    // speaks for whatever its row holds when it is pressed.

    static class RowParts
    {
        public static Label Line(string style)
        {
            var label = new Label();
            label.AddToClassList(style);
            return label;
        }

        public static Button NewButton(Action clicked, bool primary)
        {
            var button = new Button(clicked);
            button.AddToClassList("board-button");
            button.EnableInClassList("board-button--primary", primary);
            KeyboardSafety.NonFocusable(button);
            return button;
        }

        /// <summary>Tells when the pointer comes over an element (the playtest log counts the options looked at).</summary>
        public static void OnHover(VisualElement element, Action entered) => element.RegisterCallback<PointerEnterEvent>(_ => entered());

        public static void Show(VisualElement element, bool shown) => element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>The one table from a tone to its class (the colour; <see cref="MarkElement"/> is the shape).</summary>
        public static void SetTone(VisualElement element, Tone tone)
        {
            element.EnableInClassList("tone--fits", tone == Tone.Fits);
            element.EnableInClassList("tone--marginal", tone == Tone.Marginal);
            element.EnableInClassList("tone--short", tone == Tone.Short);
            element.EnableInClassList("tone--rival", tone == Tone.Rival);
            element.EnableInClassList("tone--yours", tone == Tone.Yours);
        }

        /// <summary>Labels of <paramref name="parent"/> re-worded to <paramref name="lines"/>: those there are kept, more are added, the rest hidden.</summary>
        public static void SetLines(VisualElement parent, IReadOnlyList<string> lines, string style)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (i >= parent.childCount)
                {
                    parent.Add(Line(style));
                }

                var label = (Label)parent[i];
                label.text = lines[i];
                Show(label, true);
            }

            for (int i = lines.Count; i < parent.childCount; i++)
            {
                Show(parent[i], false);
            }
        }
    }

    /// <summary>A shape and the words it goes with, toned alike (a fit line, the rival's line, a notification's sender).</summary>
    sealed class TonedLine : VisualElement
    {
        readonly MarkElement _mark = new MarkElement();
        readonly Label _text;

        public TonedLine(string style)
        {
            AddToClassList("toned-line");
            AddToClassList(style);
            _text = RowParts.Line("toned-line-text");
            Add(_mark);
            Add(_text);
        }

        public void Set(string text, Tone tone)
        {
            _text.text = text;
            _mark.Set(tone);
            RowParts.SetTone(this, tone);
            RowParts.Show(this, !string.IsNullOrEmpty(text));
        }
    }

    /// <summary>What a Manifest row's buttons do, named by its entry: the go, and — on the Jobs screen — up, down and hold.</summary>
    sealed class ManifestRowActions
    {
        public Action<string> Go, Up, Down, Hold;

        /// <summary>The pointer came over one of a row's order buttons: which ("up", "down", "hold").</summary>
        public Action<string> Hover;

        public string GoLabel = string.Empty, UpLabel = string.Empty, DownLabel = string.Empty, HoldLabel = string.Empty, ReleaseLabel = string.Empty;
    }

    sealed class ManifestRowElement : VisualElement
    {
        readonly Label _text = RowParts.Line("board-row-text"), _status = RowParts.Line("board-row-status");
        readonly TonedLine _late = new TonedLine("board-row-late");
        readonly Button _go, _up, _down, _hold;
        readonly ManifestRowActions _actions;
        string _entry = string.Empty;

        public ManifestRowElement(ManifestRowActions actions)
        {
            _actions = actions;
            AddToClassList("board-row");
            var words = new VisualElement();
            words.AddToClassList("board-row-words");
            words.Add(_text);
            words.Add(_status);
            words.Add(_late);
            Add(words);
            if (actions.Up != null)
            {
                _up = RowParts.NewButton(() => _actions.Up(_entry), false);
                _down = RowParts.NewButton(() => _actions.Down(_entry), false);
                _hold = RowParts.NewButton(() => _actions.Hold(_entry), false);
                RowParts.OnHover(_up, () => _actions.Hover?.Invoke("up"));
                RowParts.OnHover(_down, () => _actions.Hover?.Invoke("down"));
                RowParts.OnHover(_hold, () => _actions.Hover?.Invoke("hold"));
                Add(_up);
                Add(_down);
                Add(_hold);
            }

            _go = RowParts.NewButton(() => _actions.Go(_entry), true);
            Add(_go);
        }

        public void Set(ManifestLine line)
        {
            _entry = line.EntryId;
            _text.text = line.Text;
            SetStatus(line.Status);
            _late.Set(line.Late, Tone.Marginal);
            EnableInClassList("board-row--late", line.Late.Length > 0);
            _status.EnableInClassList("board-row-status--first", line.FirstFlight);
            _go.text = _actions.GoLabel;
            RowParts.Show(_go, line.OffersGo);
            if (_up != null)
            {
                _up.text = _actions.UpLabel;
                _down.text = _actions.DownLabel;
                _hold.text = line.Held ? _actions.ReleaseLabel : _actions.HoldLabel;
            }
        }

        public void SetStatus(string status) => _status.text = status;
    }

    /// <summary>What a job card's buttons do, named by its job.</summary>
    sealed class JobCardActions
    {
        public Action<string> Sign, Decline, Design;

        /// <summary>The pointer came over one of a card's buttons: the job, and which ("take", "decline", "design").</summary>
        public Action<string, string> Hover;

        public string SignLabel = string.Empty, DeclineLabel = string.Empty, DesignLabel = string.Empty;
    }

    sealed class JobCardElement : VisualElement
    {
        readonly Label _heading = RowParts.Line("board-job-heading"), _title = RowParts.Line("board-job-title"), _tag = RowParts.Line("board-job-tag");
        readonly VisualElement _lines = new VisualElement(), _buttons = new VisualElement();
        readonly TonedLine _rival = new TonedLine("board-job-rival"), _fit = new TonedLine("board-fit"), _late = new TonedLine("board-job-late");
        readonly Label _advice = RowParts.Line("board-job-advice");
        readonly Button _sign, _decline, _design;
        readonly JobCardActions _actions;
        string _job = string.Empty;

        public JobCardElement(JobCardActions actions)
        {
            _actions = actions;
            AddToClassList("board-job");
            var top = new VisualElement();
            top.AddToClassList("board-job-top");
            top.Add(_title);
            top.Add(_tag);
            Add(_heading);
            Add(top);
            Add(_lines);
            Add(_rival);
            Add(_fit);
            Add(_late);
            Add(_advice);
            _buttons.AddToClassList("board-job-buttons");
            _sign = RowParts.NewButton(() => _actions.Sign(_job), true);
            _design = RowParts.NewButton(() => _actions.Design(_job), false);
            _decline = RowParts.NewButton(() => _actions.Decline(_job), false);
            RowParts.OnHover(_sign, () => _actions.Hover?.Invoke(_job, "take"));
            RowParts.OnHover(_design, () => _actions.Hover?.Invoke(_job, "design"));
            RowParts.OnHover(_decline, () => _actions.Hover?.Invoke(_job, "decline"));
            _buttons.Add(_sign);
            _buttons.Add(_design);
            _buttons.Add(_decline);
            Add(_buttons);
        }

        public void Set(JobCard card)
        {
            _job = card.JobId;
            _heading.text = card.Heading;
            _title.text = card.Title;
            _tag.text = card.Tag;
            RowParts.Show(_tag, !string.IsNullOrEmpty(card.Tag));
            RowParts.SetLines(_lines, card.Lines, "board-job-line");
            _rival.Set(card.Rival, card.RivalTone);
            _fit.Set(card.Fit, card.FitTone);
            _late.Set(card.Late, Tone.Marginal);
            _advice.text = card.Advice;
            RowParts.Show(_advice, card.Advice.Length > 0);
            EnableInClassList("board-job--late", card.Late.Length > 0);
            EnableInClassList("board-job--signed", card.State == JobCardState.Signed);
            EnableInClassList("board-job--rival", card.State == JobCardState.Rival);
            _sign.text = _actions.SignLabel;
            _decline.text = _actions.DeclineLabel;
            _design.text = _actions.DesignLabel;
            RowParts.Show(_sign, card.OffersDecline);
            RowParts.Show(_decline, card.OffersDecline);
            RowParts.Show(_design, card.State != JobCardState.Rival);
        }
    }

    /// <summary>An open question: its words and a button an answer.</summary>
    sealed class QuestionElement : VisualElement
    {
        readonly Label _text = RowParts.Line("board-line");
        readonly VisualElement _buttons = new VisualElement();
        readonly Action<string, int> _answer, _hover;
        string _question = string.Empty;

        public QuestionElement(Action<string, int> answer, Action<string, int> hover)
        {
            _answer = answer;
            _hover = hover;
            _buttons.AddToClassList("board-job-buttons");
            Add(_text);
            Add(_buttons);
        }

        public void Set(QuestionCard card)
        {
            _question = card.QuestionId;
            _text.text = card.Text;
            for (int a = _buttons.childCount; a < card.Answers.Count; a++)
            {
                int answer = a;
                Button button = RowParts.NewButton(() => _answer(_question, answer), false);
                RowParts.OnHover(button, () => _hover(_question, answer));
                _buttons.Add(button);
            }

            for (int a = 0; a < _buttons.childCount; a++)
            {
                RowParts.Show(_buttons[a], a < card.Answers.Count);
                if (a < card.Answers.Count)
                {
                    ((Button)_buttons[a]).text = card.Answers[a];
                }
            }
        }
    }

    /// <summary>A notification: whose it is (shape, colour and name) and what happened.</summary>
    sealed class NoticeElement : VisualElement
    {
        readonly TonedLine _who = new TonedLine("board-notice-who");
        readonly Label _text = RowParts.Line("board-line");

        public NoticeElement()
        {
            AddToClassList("board-panel");
            AddToClassList("board-notice");
            Add(_who);
            Add(_text);
        }

        public void Set(NoticeCard card)
        {
            _who.Set(card.Who, card.Tone);
            _text.text = card.Text;
            RowParts.SetTone(this, card.Tone);
        }
    }

    /// <summary>A name and its value across a row (a card's facts, the Record's).</summary>
    sealed class FactRowElement : VisualElement
    {
        readonly Label _name = RowParts.Line("board-fact-name"), _value = RowParts.Line("board-fact-value");

        public FactRowElement()
        {
            AddToClassList("board-fact");
            Add(_name);
            Add(_value);
        }

        public void Set(CardRow row)
        {
            _name.text = row.Name;
            _value.text = row.Value;
        }
    }
}
