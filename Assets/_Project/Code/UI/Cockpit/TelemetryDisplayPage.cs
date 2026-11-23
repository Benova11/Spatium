using System.Collections.Generic;
using Spatium.Core.Flight;
using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Hud;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;
using UnityEngine.UIElements;

namespace Spatium.UI.Cockpit
{
    /// <summary>
    /// The right display's TELEMETRY page (return UX §11.2): SPD (with its frame), ALT (with its datum), VS, THR, the current stage's
    /// Δv and the program with its phase — the HUD's read-outs through the same formatter and the PROG chip's words (<see cref="ProgramText"/>).
    /// </summary>
    public sealed class TelemetryDisplayPage : ICockpitDisplayPage
    {
        readonly CockpitDisplaySources _sources;
        readonly ProgramChipText _chip = new ProgramChipText();
        Readout _frame, _speed, _datum, _altitude, _vertical, _throttle, _stage, _deltaV, _program;

        public TelemetryDisplayPage(CockpitDisplaySources sources)
        {
            _sources = sources;
        }

        public DisplayPageId Id => DisplayPageId.Telemetry;

        public string ElementName => "page-telemetry";

        public void Bind(VisualElement page)
        {
            _frame = new Readout(page, "spd-frame");
            _speed = new Readout(page, "spd-value", "spd-unit");
            _datum = new Readout(page, "alt-datum");
            _altitude = new Readout(page, "alt-value", "alt-unit");
            _vertical = new Readout(page, "vs-value", "vs-unit");
            _throttle = new Readout(page, "thr-value", "thr-unit");
            _stage = new Readout(page, "stage-label");
            _deltaV = new Readout(page, "dv-value", "dv-unit");
            _program = new Readout(page, "prog-value");
        }

        public void Present()
        {
            IFlightHudModel model = _sources.Flight;
            IUnitFormatter format = _sources.Format;
            _frame.SetText(Spatium.UI.Hud.SpeedFrameText.Word(model.Frame));
            _speed.Show(format.Speed(model.Speed, _speed.Field));
            _datum.SetText(model.DatumLabel ?? string.Empty);
            _altitude.Show(format.Distance(model.Altitude, _altitude.Field));
            _vertical.Show(format.SignedSpeed(model.VerticalSpeed, _vertical.Field));
            _throttle.Show(format.Percent(model.ThrottleCommand, _throttle.Field));

            double deltaV = double.NaN;
            string stage = string.Empty;
            IReadOnlyList<HudStage> stages = model.Stages;
            for (int i = 0; i < stages.Count; i++)
            {
                if (stages[i].Current)
                {
                    deltaV = stages[i].DeltaV;
                    stage = stages[i].Label;
                    break;
                }
            }

            _stage.SetText(stage);
            _deltaV.Show(format.DeltaV(deltaV, _deltaV.Field));
            ProgramStatus program = model.Program;
            _program.SetText(_chip.For(in program, model.ProgramSelection));
        }
    }
}
