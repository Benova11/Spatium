using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using Spatium.Gameplay.Ui;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The screen's keys (vehicle-assembly UX §5): <c>Ctrl+N/O/S</c>, <c>Ctrl+Shift+S</c>, <c>Ctrl+Enter</c> (launch, through the
    /// checklist), <c>Ctrl+F</c> (search), <c>F2</c> (hide UI), <c>F3</c> (centres). While a modal layer is up only <c>Esc</c>
    /// acts: it answers a sheet with its cancel, else closes the menu, else the craft browser. Otherwise ignored while a text
    /// field has the keyboard. The hall's own keys are its input presenter's (it skips them while a layer is up).
    /// </summary>
    public sealed class AssemblyKeysPresenter : IFramePresenter
    {
        readonly IAssemblyInput _input;
        readonly IUiGate _gate;
        readonly IAssemblyFlows _flows;
        readonly AssemblyPanelContext _context;
        readonly AssemblyScreenView _view;

        public AssemblyKeysPresenter(IAssemblyInput input, IUiGate gate, IAssemblyFlows flows, AssemblyPanelContext context, AssemblyScreenView view)
        {
            _input = input;
            _gate = gate;
            _flows = flows;
            _context = context;
            _view = view;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.IsBound)
            {
                return;
            }

            AssemblyInputFrame frame = _input.Read();
            if (frame.Pressed == AssemblyAction.None)
            {
                return;
            }

            if (_gate.IsModal)
            {
                // A modal layer has every key; Esc answers the topmost one (a sheet's field may hold the keyboard).
                if (frame.WasPressed(AssemblyAction.Cancel))
                {
                    CloseTopLayer();
                }

                return;
            }

            if (_gate.HasKeyboard)
            {
                return;
            }

            if (frame.WasPressed(AssemblyAction.NewCraft)) _flows.New();
            if (frame.WasPressed(AssemblyAction.OpenCraft)) _flows.Browse();
            if (frame.WasPressed(AssemblyAction.SaveCraft)) _flows.Save();
            if (frame.WasPressed(AssemblyAction.SaveCraftAs)) _flows.SaveAs();
            if (frame.WasPressed(AssemblyAction.Launch)) _flows.Launch();
            if (frame.WasPressed(AssemblyAction.HideUi)) _context.UiCommands.ToggleUiHidden();
            if (frame.WasPressed(AssemblyAction.OverlayCentres)) _context.UiCommands.ToggleCentresOverlay();
            if (frame.WasPressed(AssemblyAction.Search)) _view.Catalogue.FocusSearch();
        }

        /// <summary>The sheet answers Cancel; else the menu closes; else the craft browser closes.</summary>
        void CloseTopLayer()
        {
            if (_flows.IsAsking)
            {
                _flows.Cancel();
            }
            else if (_view.Menu.IsOpen)
            {
                _view.Menu.Close();
            }
            else if (_context.Ui.BrowserOpen)
            {
                _context.UiCommands.CloseBrowser();
            }
        }
    }
}
