using Spatium.Core.LifeSupport;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Hud;
using Spatium.UI.Hud;
using UnityEngine.UIElements;

namespace Spatium.UI.Cockpit
{
    /// <summary>
    /// The right display's SYSTEMS page (UX living-vehicle §9): PWR, SUN, CO2, LS, RCS, COMM in the HUD block's words (<see cref="SystemsText"/>),
    /// and the annunciators on its last line — BUS, CO2, O2, H2O, RCS by the rows' grades (Core's numbers), COMM informational (dark). Rebuilt on a
    /// new read of the systems model only.
    /// </summary>
    public sealed class SystemsDisplayPage : ICockpitDisplayPage
    {
        static readonly string[] LampNames = { "lamp-bus", "lamp-co2", "lamp-o2", "lamp-h2o", "lamp-rcs", "lamp-comm" };

        readonly CockpitDisplaySources _sources;
        readonly SystemsText _text;
        readonly Label[] _lamps = new Label[LampNames.Length];
        readonly int[] _lampLevels = { -1, -1, -1, -1, -1, -1 };
        Label _pwr, _sun, _cabin, _ls, _rcs, _comm;
        int _revision = -1;

        public SystemsDisplayPage(CockpitDisplaySources sources)
        {
            _sources = sources;
            _text = new SystemsText(sources.Format, sources.SystemsRules);
        }

        public DisplayPageId Id => DisplayPageId.Systems;

        public string ElementName => "page-systems";

        public void Bind(VisualElement page)
        {
            _pwr = page.Q<Label>("sys-pwr");
            _sun = page.Q<Label>("sys-sun");
            _cabin = page.Q<Label>("sys-cabin");
            _ls = page.Q<Label>("sys-ls");
            _rcs = page.Q<Label>("sys-rcs");
            _comm = page.Q<Label>("sys-comm");
            for (int i = 0; i < LampNames.Length; i++)
            {
                _lamps[i] = page.Q<Label>(LampNames[i]);
            }
        }

        public void Present()
        {
            ISystemsReadModel m = _sources.Systems;
            if (!m.HasVehicle || m.Revision == _revision)
            {
                return;
            }

            _revision = m.Revision;
            double age = System.Math.Max(0, _sources.Flight.SimTime - m.ReadTime);
            _pwr.text = m.HasPower ? _text.PowerRow(m, age, false) : "—";
            _sun.text = m.HasPower ? _text.SourceRow(m, age) : "—";
            bool crewed = m.HasLife && m.Life.Crew > 0;
            _cabin.text = crewed ? _text.CabinRow(m) : "—";
            string first = crewed ? _text.LifeField(m, age) : string.Empty;
            _ls.text = first.Length > 0 ? first + " first" : "—";
            _rcs.text = m.HasRcs ? _text.RcsRow(m) : "—";
            _comm.text = m.HasComms ? _text.CommsRow(m, age) : "—";

            SystemsLevels levels = m.Levels;
            SystemsLevelRules rules = _sources.SystemsRules;
            LifeSupportReadout life = m.Life;
            ResourceId firstPool = crewed ? life.FirstEmpty : default;
            ReadoutLevel oxygen = crewed ? rules.Oxygen(in life) : ReadoutLevel.None;
            Lamp(0, levels.Power);
            Lamp(1, crewed ? rules.CarbonDioxide(in life) : ReadoutLevel.None);
            Lamp(2, oxygen != ReadoutLevel.None ? oxygen : firstPool == LifeSupportResources.Oxygen ? levels.Pools : ReadoutLevel.None);
            Lamp(3, firstPool == LifeSupportResources.Water ? levels.Pools : ReadoutLevel.None);
            Lamp(4, levels.Rcs);
            Lamp(5, ReadoutLevel.None);
        }

        void Lamp(int index, ReadoutLevel level)
        {
            if (_lamps[index] == null || _lampLevels[index] == (int)level)
            {
                return;
            }

            _lampLevels[index] = (int)level;
            _lamps[index].EnableInClassList("mfd-lamp--caution", level == ReadoutLevel.Caution);
            _lamps[index].EnableInClassList("mfd-lamp--warning", level == ReadoutLevel.Warning);
        }
    }
}
