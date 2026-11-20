using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// One row group of the stage stack (vehicle-assembly UX §6.1): the stage number (drag it to reorder), the conditions chip,
    /// a remove button, the figures line (Δv, TWR, burn time), the masses, the item chips (drag them between stages) and the
    /// staging-check badges. Chips and badges are pooled. Built and wired by <see cref="StageStackView"/>.
    /// </summary>
    sealed class StageRowView
    {
        readonly List<Label> _chips = new List<Label>();
        readonly List<Label> _badges = new List<Label>();

        public StageRowView()
        {
            Root = UiFactory.Box("stage-group");
            VisualElement head = UiFactory.Box("row stage-head");
            Number = UiFactory.Label("t-label stage-number");
            Number.tooltip = "Drag to reorder";
            head.Add(Number);
            Chips = UiFactory.Box("stage-chips");
            head.Add(Chips);
            head.Add(UiFactory.Box("spacer"));
            Condition = UiFactory.Label("chip condition-chip");
            Condition.tooltip = "Read-out conditions";
            head.Add(Condition);
            Remove = UiFactory.Label("icon-button stage-remove", "×");
            Remove.tooltip = "Remove the stage; its parts go to the unstaged tray";
            head.Add(Remove);
            Root.Add(head);

            Figures = UiFactory.Box("row stage-figures");
            DeltaV = UiFactory.Label("t-mono-caption stage-dv");
            Twr = UiFactory.Label("t-mono-caption stage-twr");
            Burn = UiFactory.Label("t-mono-caption stage-burn");
            Figures.Add(DeltaV);
            Figures.Add(Twr);
            Figures.Add(Burn);
            Root.Add(Figures);
            Mass = UiFactory.Label("t-mono-caption stage-mass");
            Root.Add(Mass);
            Badges = UiFactory.Box("stage-badges");
            Root.Add(Badges);
        }

        public VisualElement Root { get; }
        public Label Number { get; }
        public Label Condition { get; }
        public Label Remove { get; }
        public VisualElement Figures { get; }
        public Label DeltaV { get; }
        public Label Twr { get; }
        public Label Burn { get; }
        public Label Mass { get; }
        public VisualElement Chips { get; }
        public VisualElement Badges { get; }

        public int ChipCount { get; private set; }

        public Label Chip(int index) => _chips[index];

        /// <summary>Shows <paramref name="count"/> chips, building more through <paramref name="make"/> (which wires them).</summary>
        public void SetChipCount(int count, System.Func<int, Label> make)
        {
            while (_chips.Count < count)
            {
                Label chip = make(_chips.Count);
                Chips.Add(chip);
                _chips.Add(chip);
            }

            for (int i = 0; i < _chips.Count; i++)
            {
                UiFactory.Show(_chips[i], i < count);
            }

            ChipCount = count;
        }

        public void SetBadgeCount(int count)
        {
            while (_badges.Count < count)
            {
                // Shape and word, never colour alone: a diamond glyph before the check's words.
                VisualElement line = UiFactory.Box("row stage-badge");
                line.Add(UiFactory.Box("diamond"));
                Label badge = UiFactory.Label("stage-badge-text");
                line.Add(badge);
                Badges.Add(line);
                _badges.Add(badge);
            }

            for (int i = 0; i < _badges.Count; i++)
            {
                UiFactory.Show(_badges[i].parent, i < count);
            }
        }

        /// <summary>A badge's text label (its parent is the badge line, which carries the level class).</summary>
        public Label Badge(int index) => _badges[index];
    }
}
