using System;
using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// Drives the launch checklist (vehicle-assembly UX §9): the header (<c>READY</c>, <c>READY - 2 cautions</c>,
    /// <c>2 BLOCKERS</c>) and a line per item in the spec's words with its numbers. A click on a line selects and frames the
    /// parts concerned and turns on the overlay that shows the cause (the centres, for the CoP and thrust-line checks);
    /// <c>[Delete loose]</c> deletes the loose parts.
    /// </summary>
    public sealed class ChecklistPresenter : IFramePresenter, IDisposable
    {
        static readonly string[] Words = { "ADVISORY", "CAUTION", "BLOCKER" };

        readonly AssemblyScreenView _view;
        readonly AssemblyReadouts _readouts;
        readonly AssemblyHall _hall;
        readonly AssemblyPanelContext _context;

        ChecklistView _list;
        int _revision = -1;

        public ChecklistPresenter(AssemblyScreenView view, AssemblyReadouts readouts, AssemblyHall hall, AssemblyPanelContext context)
        {
            _view = view;
            _readouts = readouts;
            _hall = hall;
            _context = context;
        }

        public void Present(float frameSeconds)
        {
            if (_list == null)
            {
                if (!_view.TryBind())
                {
                    return;
                }

                _list = _view.Checklist;
                _list.LineClicked += OnLine;
                _list.ActionClicked += OnAction;
            }

            IAssemblyScreenModel model = _readouts.Model;
            if (model.Revision == _revision)
            {
                return;
            }

            _revision = model.Revision;
            DesignChecklist checklist = model.Checklist;
            if (!model.HasVehicle)
            {
                _list.SetHeader("CHECKLIST  empty hall", "checklist--caution");
                _list.SetLineCount(0);
                return;
            }

            _list.SetHeader(Header(checklist), checklist.BlockerCount > 0 ? "checklist--blocked" : checklist.CautionCount > 0 ? "checklist--caution" : "checklist--ready");
            IReadOnlyList<ChecklistItem> items = checklist.Items;
            _list.SetLineCount(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                ChecklistItem item = items[i];
                _list.SetLine(i, (int)item.Severity, Words[(int)item.Severity], _readouts.Text.Checklist(item, model.Design, model.Target),
                    item.Id == ChecklistItemId.LooseParts ? "DELETE LOOSE" : string.Empty);
            }
        }

        public void Dispose()
        {
            if (_list != null)
            {
                _list.LineClicked -= OnLine;
                _list.ActionClicked -= OnAction;
            }
        }

        static string Header(DesignChecklist checklist)
        {
            if (checklist.BlockerCount > 0)
            {
                return "CHECKLIST  " + checklist.BlockerCount + (checklist.BlockerCount == 1 ? " BLOCKER" : " BLOCKERS");
            }

            return checklist.CautionCount > 0
                ? "CHECKLIST  READY - " + checklist.CautionCount + (checklist.CautionCount == 1 ? " caution" : " cautions")
                : "CHECKLIST  READY";
        }

        void OnLine(int index)
        {
            IReadOnlyList<ChecklistItem> items = _readouts.Model.Checklist.Items;
            if (index >= items.Count)
            {
                return;
            }

            ChecklistItem item = items[index];
            if ((item.Id == ChecklistItemId.CentreOfPressureAhead || item.Id == ChecklistItemId.UnbalancedThrust) && !_context.Ui.CentresOverlay)
            {
                _context.UiCommands.ToggleCentresOverlay();
            }

            if (item.PartInstanceIds.Count > 0)
            {
                _hall.Commands.Select(item.PartInstanceIds[0]);
                _hall.Camera.FrameSelection();
            }
            else
            {
                _hall.Camera.FrameAll();
            }
        }

        void OnAction(int index)
        {
            IReadOnlyList<ChecklistItem> items = _readouts.Model.Checklist.Items;
            if (index < items.Count && items[index].Id == ChecklistItemId.LooseParts)
            {
                _readouts.Commands.DeleteLoose();
            }
        }
    }
}
