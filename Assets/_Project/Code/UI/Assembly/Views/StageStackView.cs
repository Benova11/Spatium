using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The stage stack / staging editor (vehicle-assembly UX §6.1): a header (auto-staging state, reset, the all-stages condition
    /// selector) and one row group per displayed row, pooled. Rows are in display order (the presenter maps them to stages).
    /// Dragging a chip onto a row moves it there, onto the gap between rows makes a new stage; dragging a row's number onto
    /// another row reorders. The drop target shows a 2 px accent line. Passive: it reports display rows, never stages.
    /// </summary>
    public sealed class StageStackView
    {
        const float DragThreshold = 4f;
        const float GapBand = 0.22f;

        readonly ScrollView _list;
        readonly Label _auto, _allConditions;
        readonly List<StageRowView> _rows = new List<StageRowView>();
        int _rowCount;

        // Drag state: what is held (a chip of a row, or a row's header), where it was pressed, and the current target.
        int _dragRow = -1, _dragChip = -1, _targetRow = -1, _targetGap = -1;
        bool _dragging;
        Vector2 _pressedAt;

        public StageStackView(VisualElement root)
        {
            _list = UiFactory.Require<ScrollView>(root, "stage-list");
            _auto = UiFactory.Require<Label>(root, "stage-auto");
            _allConditions = UiFactory.Require<Label>(root, "stage-all-conditions");
            UiFactory.Require<Button>(root, "stage-reset").clicked += () => ResetClicked?.Invoke();
            _allConditions.RegisterCallback<ClickEvent>(_ => AllConditionsClicked?.Invoke(_allConditions));
        }

        public event Action ResetClicked;

        /// <summary>The header's condition selector (its element, to anchor the menu).</summary>
        public event Action<VisualElement> AllConditionsClicked;

        /// <summary>A row's condition chip (display row, element).</summary>
        public event Action<int, VisualElement> ConditionClicked;

        /// <summary>A row's remove button (display row).</summary>
        public event Action<int> RemoveClicked;

        /// <summary>A chip was clicked without dragging (display row, chip).</summary>
        public event Action<int, int> ChipClicked;

        /// <summary>A chip was dropped on a row (from row, chip, to row).</summary>
        public event Action<int, int, int> ChipDroppedOnRow;

        /// <summary>A chip was dropped on a gap (from row, chip, gap: 0 above the first row … row count below the last).</summary>
        public event Action<int, int, int> ChipDroppedInGap;

        /// <summary>A row's number was dropped on another row (from row, to row).</summary>
        public event Action<int, int> RowDropped;

        public void SetAuto(bool on)
        {
            UiFactory.SetText(_auto, on ? "AUTO ON" : "AUTO OFF");
            _auto.EnableInClassList("chip--engaged", on);
        }

        public void SetAllConditions(string label) => UiFactory.SetText(_allConditions, label);

        /// <summary>Shows <paramref name="count"/> rows (building more when needed).</summary>
        public void SetRowCount(int count)
        {
            while (_rows.Count < count)
            {
                int index = _rows.Count;
                var row = new StageRowView();
                row.Condition.RegisterCallback<ClickEvent>(_ => ConditionClicked?.Invoke(index, row.Condition));
                row.Remove.RegisterCallback<ClickEvent>(_ => RemoveClicked?.Invoke(index));
                WireDrag(row.Number, index, -1);
                _list.Add(row.Root);
                _rows.Add(row);
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                UiFactory.Show(_rows[i].Root, i < count);
            }

            _rowCount = count;
        }

        /// <summary>A row's header: number (<c>S4</c>, or the tray's title), condition chip (empty hides it), removable or not; tray rows are styled apart.</summary>
        public void SetRowHeader(int row, string number, string condition, bool removable, bool tray)
        {
            StageRowView view = _rows[row];
            UiFactory.SetText(view.Number, number);
            UiFactory.SetText(view.Condition, condition);
            UiFactory.Show(view.Condition, !string.IsNullOrEmpty(condition));
            UiFactory.Show(view.Remove, removable);
            view.Root.EnableInClassList("stage-group--tray", tray);
        }

        /// <summary>A row's figures; a non-burning stage passes empty strings (one line, items only).</summary>
        public void SetRowFigures(int row, string deltaV, string twr, string burn, string mass)
        {
            StageRowView view = _rows[row];
            bool burning = !string.IsNullOrEmpty(deltaV);
            UiFactory.Show(view.Figures, burning);
            UiFactory.Show(view.Mass, burning);
            UiFactory.SetText(view.DeltaV, deltaV);
            UiFactory.SetText(view.Twr, twr);
            UiFactory.SetText(view.Burn, burn);
            UiFactory.SetText(view.Mass, mass);
        }

        /// <summary>Highlights the row (the lift-off stage, or the stage a hover concerns).</summary>
        public void SetRowClass(int row, string className, bool on) => _rows[row].Root.EnableInClassList(className, on);

        public void SetChipCount(int row, int count)
        {
            StageRowView view = _rows[row];
            view.SetChipCount(count, chip =>
            {
                Label label = UiFactory.Label("chip stage-chip");
                label.tooltip = "Drag to another stage, or between stages for a new one";
                WireDrag(label, row, chip);
                return label;
            });
        }

        public void SetChip(int row, int chip, string text, bool caution)
        {
            Label label = _rows[row].Chip(chip);
            UiFactory.SetText(label, text);
            label.EnableInClassList("stage-chip--caution", caution);
        }

        public void SetBadgeCount(int row, int count) => _rows[row].SetBadgeCount(count);

        /// <summary>A staging-check badge: its words and level class (<c>badge--caution</c> / <c>badge--blocker</c>).</summary>
        public void SetBadge(int row, int badge, string text, bool blocker)
        {
            Label label = _rows[row].Badge(badge);
            UiFactory.SetText(label, text);
            label.parent.EnableInClassList("stage-badge--blocker", blocker);
        }

        void WireDrag(VisualElement handle, int row, int chip)
        {
            handle.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0)
                {
                    return;
                }

                handle.CapturePointer(e.pointerId);
                _dragRow = row;
                _dragChip = chip;
                _dragging = false;
                _pressedAt = e.position;
                e.StopPropagation();
            });
            handle.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!handle.HasPointerCapture(e.pointerId))
                {
                    return;
                }

                if (!_dragging && ((Vector2)e.position - _pressedAt).magnitude > DragThreshold)
                {
                    _dragging = true;
                    handle.AddToClassList("dragging");
                }

                if (_dragging)
                {
                    Target(e.position);
                }
            });
            handle.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!handle.HasPointerCapture(e.pointerId))
                {
                    return;
                }

                // Drop before releasing, so the release's capture-out finds no drag left to cancel.
                handle.RemoveFromClassList("dragging");
                Drop();
                handle.ReleasePointer(e.pointerId);
            });
            handle.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                // The capture was lost mid-press (focus change, another capture): the drag is abandoned, nothing drops.
                if (_dragRow == row && _dragChip == chip)
                {
                    handle.RemoveFromClassList("dragging");
                    CancelDrag();
                }
            });
        }

        void CancelDrag()
        {
            ClearMarks();
            _dragRow = _dragChip = _targetRow = _targetGap = -1;
            _dragging = false;
        }

        /// <summary>Finds the row or gap under <paramref name="position"/> (panel space) and marks it.</summary>
        void Target(Vector2 position)
        {
            int row = -1, gap = -1;
            for (int i = 0; i < _rowCount; i++)
            {
                Rect bounds = _rows[i].Root.worldBound;
                if (position.y < bounds.yMin || position.y > bounds.yMax)
                {
                    continue;
                }

                float t = (position.y - bounds.yMin) / Mathf.Max(1f, bounds.height);
                if (_dragChip >= 0 && t < GapBand)
                {
                    gap = i;
                }
                else if (_dragChip >= 0 && t > 1f - GapBand)
                {
                    gap = i + 1;
                }
                else
                {
                    row = i;
                }

                break;
            }

            if (row == _targetRow && gap == _targetGap)
            {
                return;
            }

            ClearMarks();
            _targetRow = row;
            _targetGap = gap;
            if (row >= 0)
            {
                _rows[row].Root.AddToClassList("stage-group--drop");
            }
            else if (gap >= 0 && gap < _rowCount)
            {
                _rows[gap].Root.AddToClassList("stage-group--gap-above");
            }
            else if (gap == _rowCount && _rowCount > 0)
            {
                _rows[_rowCount - 1].Root.AddToClassList("stage-group--gap-below");
            }
        }

        void Drop()
        {
            int from = _dragRow, chip = _dragChip, row = _targetRow, gap = _targetGap;
            bool dragged = _dragging;
            ClearMarks();
            _dragRow = _dragChip = _targetRow = _targetGap = -1;
            _dragging = false;
            if (!dragged)
            {
                if (chip >= 0)
                {
                    ChipClicked?.Invoke(from, chip);
                }

                return;
            }

            if (chip >= 0 && row >= 0 && row != from)
            {
                ChipDroppedOnRow?.Invoke(from, chip, row);
            }
            else if (chip >= 0 && gap >= 0)
            {
                ChipDroppedInGap?.Invoke(from, chip, gap);
            }
            else if (chip < 0 && row >= 0 && row != from)
            {
                RowDropped?.Invoke(from, row);
            }
        }

        void ClearMarks()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                VisualElement root = _rows[i].Root;
                root.RemoveFromClassList("stage-group--drop");
                root.RemoveFromClassList("stage-group--gap-above");
                root.RemoveFromClassList("stage-group--gap-below");
            }
        }
    }
}
