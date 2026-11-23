using System;
using System.Collections.Generic;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// Drives the engineering column's SYSTEMS section (UX living-vehicle §8.1) from <see cref="ISystemsHallModel"/>: header with crew, target and
    /// verdict, the rows in the spec's words; hidden in an empty hall; a click on the header folds it. Rebuilds only when the model's revision changes.
    /// </summary>
    public sealed class SystemsHallPresenter : IFramePresenter, IDisposable
    {
        readonly AssemblyScreenView _view;
        readonly ISystemsHallModel _model;
        readonly SystemsHallText _text;
        readonly List<string> _lines = new List<string>();
        readonly List<string> _tips = new List<string>();
        SystemsHallView _panel;
        int _revision = -1;
        bool _folded;

        public SystemsHallPresenter(AssemblyScreenView view, ISystemsHallModel model, IUnitFormatter format)
        {
            _view = view;
            _model = model;
            _text = new SystemsHallText(format);
        }

        public void Present(float frameSeconds)
        {
            if (_panel == null)
            {
                if (!_view.TryBind())
                {
                    return;
                }

                _panel = _view.Systems;
                _panel.HeaderClicked += OnHeader;
            }

            if (_model.Revision == _revision)
            {
                return;
            }

            _revision = _model.Revision;
            _panel.SetVisible(_model.HasVehicle);
            if (!_model.HasVehicle)
            {
                return;
            }

            _panel.SetHeader(_text.Title(_model), SystemsHallText.Verdict(_model), _model.CautionCount > 0);
            _panel.SetFolded(_folded);
            _text.Rows(_model, _lines, _tips);
            _panel.SetLineCount(_lines.Count);
            for (int i = 0; i < _lines.Count; i++)
            {
                _panel.SetLine(i, _lines[i], _tips[i]);
            }
        }

        public void Dispose()
        {
            if (_panel != null)
            {
                _panel.HeaderClicked -= OnHeader;
            }
        }

        void OnHeader()
        {
            _folded = !_folded;
            _panel.SetFolded(_folded);
        }
    }
}
