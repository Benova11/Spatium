using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Company
{
    /// <summary>Which side of a strip's line each company's marks stand on.</summary>
    public enum StripSides
    {
        /// <summary>The calendar (UX §2.6): the rival's above the line, yours and the deadlines below.</summary>
        RivalAbove = 0,

        /// <summary>The Record's timeline (UX §6): yours above the line, the rival's below.</summary>
        YoursAbove = 1,
    }

    /// <summary>
    /// A strip of days along a line (S8 T4) — the Board's calendar (year-one UX §2.6: today at the left, a tick every ten days) and the
    /// Record's timeline (§6: the year, a tick a month) — with one company's marks above the line and the other's below. Each mark's
    /// words go in the first row on its side that has room for them, so no two overprint (the thin Board's did); a leader joins each to
    /// its day. While time runs the calendar slides (<see cref="SetShift"/>: a transform, nothing is laid out or drawn again). Marks
    /// are kept by key: a mark that is still there is the same label, moved.
    /// </summary>
    public sealed class CalendarStripElement : VisualElement
    {
        /// <summary>A row of words' height, the ticks' own row under the line, and half a tick, panel pixels.</summary>
        const float LaneHeight = 15f, TickRow = 17f, TickHalf = 3f, TopMargin = 4f, LineGap = 6f;

        /// <summary>Rows of words on each side of the line, and the line's place from the strip's top.</summary>
        readonly int _laneCount;
        readonly float _lineTop;
        readonly StripSides _sides;

        /// <summary>A label's width is judged from its length: a character of the caption face and the label's own padding, panel pixels.</summary>
        const float CharacterWidth = 6.6f, LabelPadding = 12f, LabelGap = 8f;

        static readonly CustomStyleProperty<Color> AccentProperty = new CustomStyleProperty<Color>("--accent");
        static readonly CustomStyleProperty<Color> RivalProperty = new CustomStyleProperty<Color>("--rival");
        static readonly CustomStyleProperty<Color> CautionProperty = new CustomStyleProperty<Color>("--caution");
        static readonly CustomStyleProperty<Color> LineProperty = new CustomStyleProperty<Color>("--line-strong");
        static readonly CustomStyleProperty<Color> WarningProperty = new CustomStyleProperty<Color>("--warning");

        readonly VisualElement _content;
        readonly KeyedRows<Label> _labels;
        readonly List<CalendarMark> _marks = new List<CalendarMark>();
        readonly List<int> _lanes = new List<int>();
        readonly float[] _laneEnd;
        float _shift;
        Color _accent = new Color(0.357f, 0.761f, 0.812f), _rival = new Color(0.66f, 0.55f, 0.77f), _caution = new Color(0.89f, 0.65f, 0.23f),
            _line = new Color(0.353f, 0.404f, 0.459f), _warning = new Color(0.9f, 0.33f, 0.3f);

        /// <param name="lanes">Rows of words on each side of the line (the strip is as tall as they need: <see cref="Height"/>).</param>
        public CalendarStripElement(int lanes, StripSides sides)
        {
            _laneCount = Mathf.Max(1, lanes);
            _lineTop = TopMargin + _laneCount * LaneHeight + LineGap;
            _sides = sides;
            _laneEnd = new float[2 * _laneCount];
            style.height = Height;
            AddToClassList("board-strip-view");
            pickingMode = PickingMode.Ignore;
            _content = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            _content.AddToClassList("board-strip-content");
            _content.generateVisualContent += Paint;
            Add(_content);
            _labels = new KeyedRows<Label>(_content, NewLabel);
            RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
            RegisterCallback<GeometryChangedEvent>(_ => Place());
        }

        /// <summary>The strip's height for its rows, panel pixels.</summary>
        public float Height => _lineTop + TickRow + _laneCount * LaneHeight + TopMargin;

        public void Set(IReadOnlyList<CalendarMark> marks)
        {
            _marks.Clear();
            for (int i = 0; i < marks.Count; i++)
            {
                _marks.Add(marks[i]);
            }

            Place();
        }

        /// <summary>Slides the strip right by a share of its width (the days the screen is still behind the company's own; 0 at rest).</summary>
        public void SetShift(float fraction)
        {
            if (Mathf.Approximately(fraction, _shift))
            {
                return;
            }

            _shift = fraction;
            _content.style.translate = new Translate(Length.Percent(100f * fraction), 0f);
        }

        static Label NewLabel()
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList("board-mark");
            return label;
        }

        void OnStyle(CustomStyleResolvedEvent e)
        {
            if (e.customStyle.TryGetValue(AccentProperty, out Color accent)) _accent = accent;
            if (e.customStyle.TryGetValue(RivalProperty, out Color rival)) _rival = rival;
            if (e.customStyle.TryGetValue(CautionProperty, out Color caution)) _caution = caution;
            if (e.customStyle.TryGetValue(LineProperty, out Color line)) _line = line;
            if (e.customStyle.TryGetValue(WarningProperty, out Color warning)) _warning = warning;
            _content.MarkDirtyRepaint();
        }

        bool Above(CalendarMarkKind kind) => kind == CalendarMarkKind.Rival == (_sides == StripSides.RivalAbove);

        /// <summary>Where a lane's words stand from the strip's top: above the line going up, below it (under the ticks' dates) going down.</summary>
        float LaneTop(bool above, int lane) => above ? _lineTop - LineGap - (lane + 1) * LaneHeight : _lineTop + TickRow + lane * LaneHeight;

        /// <summary>The one table from a mark's kind to its colour and its shape.</summary>
        Color ColourOf(CalendarMarkKind kind) =>
            kind == CalendarMarkKind.Rival ? _rival : kind == CalendarMarkKind.Due ? _caution : kind == CalendarMarkKind.Lost ? _warning : _accent;

        static Tone ShapeOf(CalendarMarkKind kind) =>
            kind == CalendarMarkKind.Rival ? Tone.Rival : kind == CalendarMarkKind.Due ? Tone.Marginal : kind == CalendarMarkKind.Lost ? Tone.Short : Tone.Yours;

        void Place()
        {
            _content.MarkDirtyRepaint();
            float width = contentRect.width;
            _lanes.Clear();
            if (float.IsNaN(width) || width <= 0f)
            {
                return;
            }

            for (int i = 0; i < _laneEnd.Length; i++)
            {
                _laneEnd[i] = float.NegativeInfinity;
            }

            _labels.Begin();
            for (int i = 0; i < _marks.Count; i++)
            {
                CalendarMark mark = _marks[i];
                float x = mark.Position * width;
                Label label = _labels.Row(mark.Key);
                label.text = mark.Label;
                label.EnableInClassList("board-mark--tick", mark.Kind == CalendarMarkKind.Tick);
                label.EnableInClassList("board-mark--rival", mark.Kind == CalendarMarkKind.Rival);
                label.EnableInClassList("board-mark--due", mark.Kind == CalendarMarkKind.Due);
                label.EnableInClassList("board-mark--lost", mark.Kind == CalendarMarkKind.Lost);
                if (mark.Kind == CalendarMarkKind.Tick)
                {
                    _lanes.Add(-1);
                    label.style.left = x + 3f;
                    label.style.top = _lineTop + 2f;
                    continue;
                }

                // Marks come in day order: the first row whose last words end before this day takes these; a full side takes the row that frees first.
                float textWidth = LabelPadding + CharacterWidth * mark.Label.Length;
                bool above = Above(mark.Kind), hangsLeft = x + textWidth > width && x - textWidth > 0f;
                float from = hangsLeft ? x - textWidth : x;
                int side = above ? 0 : _laneCount, lane = 0;
                for (int l = 0; l < _laneCount; l++)
                {
                    if (_laneEnd[side + l] <= from)
                    {
                        lane = l;
                        break;
                    }

                    lane = _laneEnd[side + l] < _laneEnd[side + lane] ? l : lane;
                }

                _laneEnd[side + lane] = from + textWidth + LabelGap;
                _lanes.Add(lane);
                label.style.left = from;
                label.style.top = LaneTop(above, lane);
            }

            _labels.End();
        }

        void Paint(MeshGenerationContext context)
        {
            Rect area = _content.contentRect;
            if (area.width <= 0f || _lanes.Count != _marks.Count)
            {
                return;
            }

            Painter2D painter = context.painter2D;
            painter.lineWidth = 1f;
            painter.strokeColor = _line;
            // The line runs a strip's width past both ends: it is still there when the strip slides.
            Line(painter, new Vector2(-area.width, _lineTop), new Vector2(2f * area.width, _lineTop));
            for (int i = 0; i < _marks.Count; i++)
            {
                CalendarMark mark = _marks[i];
                float x = mark.Position * area.width;
                if (mark.Kind == CalendarMarkKind.Tick)
                {
                    painter.strokeColor = _line;
                    Line(painter, new Vector2(x, _lineTop - TickHalf), new Vector2(x, _lineTop + TickHalf + 10f));
                    continue;
                }

                bool above = Above(mark.Kind);
                Color colour = ColourOf(mark.Kind);
                painter.strokeColor = colour;
                painter.lineWidth = 1f;
                float end = LaneTop(above, _lanes[i]) + (above ? LaneHeight : 0f);
                Line(painter, new Vector2(x, _lineTop), new Vector2(x, end));
                MarkElement.Draw(painter, ShapeOf(mark.Kind), new Vector2(x, _lineTop), 4f, colour);
            }
        }

        static void Line(Painter2D painter, Vector2 from, Vector2 to)
        {
            painter.BeginPath();
            painter.MoveTo(from);
            painter.LineTo(to);
            painter.Stroke();
        }
    }
}
