using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Hud;
using Spatium.UI.Elements;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;
using UnityEngine.UIElements;

namespace Spatium.UI.Cockpit
{
    /// <summary>
    /// The centre display's ATTITUDE page (return UX §11.2): the HUD's attitude ball with the same glyphs (one pose mapping,
    /// <see cref="HudBall"/>), the held mode, and HDG / PIT / ROL through the HUD's formatter.
    /// </summary>
    public sealed class AttitudeDisplayPage : ICockpitDisplayPage
    {
        readonly CockpitDisplaySources _sources;
        Readout _hold, _heading, _pitch, _roll;
        AttitudeBallElement _ball;

        public AttitudeDisplayPage(CockpitDisplaySources sources)
        {
            _sources = sources;
        }

        public DisplayPageId Id => DisplayPageId.Attitude;

        public string ElementName => "page-attitude";

        public void Bind(VisualElement page)
        {
            _hold = new Readout(page, "hold-value");
            _heading = new Readout(page, "hdg-value");
            _pitch = new Readout(page, "pit-value");
            _roll = new Readout(page, "rol-value");
            _ball = new AttitudeBallElement { name = "adi" };
            VisualElement host = page.Q("adi-host");
            host.Clear();
            host.Add(_ball);
        }

        public void Present()
        {
            IFlightHudModel model = _sources.Flight;
            IUnitFormatter format = _sources.Format;
            HudAttitude attitude = model.Attitude;
            bool valid = model.HasVehicle && !model.VehicleLost;
            _ball.SetPose(HudBall.Pose(attitude, valid, model.HoldMode, _sources.Planning));
            _hold.SetText(HoldTable.LabelOf(model.HoldMode));
            _heading.Show(format.Heading(valid ? attitude.Angles.Heading : double.NaN, _heading.Field));
            _pitch.Show(format.Pitch(valid ? attitude.Angles.Pitch : double.NaN, _pitch.Field));
            _roll.Show(format.Roll(valid ? attitude.Angles.Roll : double.NaN, _roll.Field));
        }
    }
}
