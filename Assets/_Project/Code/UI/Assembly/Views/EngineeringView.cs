using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The engineering column's top: the vehicle totals (value + unit + conditions) and the Δv budget strip against the target
    /// (vehicle-assembly UX §8) with its legs' and stages' labels. Passive; labels are pooled.
    /// </summary>
    public sealed class EngineeringView
    {
        static readonly string[] Keys = { "MASS WET", "MASS DRY", "HEIGHT", "DIAMETER", "PARTS", "Δv", "Δv VAC", "TWR" };

        readonly Label[] _values = new Label[Keys.Length];
        readonly Label[] _units = new Label[Keys.Length];
        readonly VisualElement _vehicle, _budget, _legLabels, _stageLabels;
        readonly Label _budgetTitle, _budgetVerdict, _budgetRequired;
        readonly BudgetStripElement _strip;
        readonly List<Label> _legPool = new List<Label>();
        readonly List<Label> _stagePool = new List<Label>();

        public EngineeringView(VisualElement root)
        {
            _vehicle = UiFactory.Require<VisualElement>(root, "vehicle-rows");
            for (int i = 0; i < Keys.Length; i++)
            {
                VisualElement row = UiFactory.Box("row kv-row eng-row");
                row.Add(UiFactory.Label("t-caption kv-key eng-key", Keys[i]));
                _values[i] = UiFactory.Label("t-value eng-value", "—");
                row.Add(_values[i]);
                _units[i] = UiFactory.Label("t-caption unit eng-unit");
                row.Add(_units[i]);
                _vehicle.Add(row);
            }

            _budget = UiFactory.Require<VisualElement>(root, "budget-block");
            _budgetTitle = UiFactory.Require<Label>(root, "budget-title");
            _budgetVerdict = UiFactory.Require<Label>(root, "budget-verdict");
            _budgetRequired = UiFactory.Require<Label>(root, "budget-required");
            _legLabels = UiFactory.Require<VisualElement>(root, "budget-legs");
            _stageLabels = UiFactory.Require<VisualElement>(root, "budget-stages");
            _strip = new BudgetStripElement();
            UiFactory.Require<VisualElement>(root, "budget-strip-host").Add(_strip);
        }

        /// <summary>A vehicle row's value and unit (unit carries the conditions: <c>m/s as configured</c>, <c>Earth SL</c>).</summary>
        public void SetField(VehicleField field, string value, string unit)
        {
            UiFactory.SetText(_values[(int)field], value);
            UiFactory.SetText(_units[(int)field], unit);
        }

        /// <summary>Dims the read-outs while they wait for a fresh analysis (UX §13 slow recompute).</summary>
        public void SetStale(bool stale) => _vehicle.EnableInClassList("stale", stale);

        public void SetBudgetVisible(bool visible) => UiFactory.Show(_budget, visible);

        /// <summary>The budget's header: target (with <c>est.</c>), the verdict (short / margin, caution when short), required total.</summary>
        public void SetBudgetHeader(string title, string verdict, bool shortfall, string required)
        {
            UiFactory.SetText(_budgetTitle, title);
            UiFactory.SetText(_budgetVerdict, verdict);
            _budgetVerdict.EnableInClassList("c-caution", shortfall);
            _budgetVerdict.EnableInClassList("c-nominal", !shortfall);
            UiFactory.SetText(_budgetRequired, required);
        }

        /// <summary>Starts the strip's geometry (fractions of its width).</summary>
        public void BeginStrip(float availableEnd, float requiredEnd, int legs, int stages)
        {
            _strip.Clear(availableEnd, requiredEnd);
            Pool(_legPool, _legLabels, legs, "t-mono-caption budget-leg-label");
            Pool(_stagePool, _stageLabels, stages, "t-mono-caption budget-stage-label");
        }

        public void SetLeg(int index, float start, float width, string label, string tooltip, bool shortfall)
        {
            _strip.AddLeg(start, width);
            Place(_legPool[index], start, width, label);
            _legPool[index].tooltip = tooltip;
            _legPool[index].EnableInClassList("c-caution", shortfall);
        }

        public void SetStage(int index, float start, float width, string label)
        {
            _strip.AddStage(start, width);
            Place(_stagePool[index], start, width, label);
        }

        public void CommitStrip() => _strip.Commit();

        static void Place(Label label, float start, float width, string text)
        {
            UiFactory.SetText(label, text);
            label.style.left = new Length(start * 100f, LengthUnit.Percent);
            label.style.width = new Length(width * 100f, LengthUnit.Percent);
        }

        static void Pool(List<Label> pool, VisualElement host, int count, string classes)
        {
            while (pool.Count < count)
            {
                Label label = UiFactory.Label(classes);
                host.Add(label);
                pool.Add(label);
            }

            for (int i = 0; i < pool.Count; i++)
            {
                UiFactory.Show(pool[i], i < count);
            }
        }
    }
}
