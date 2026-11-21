using System.Text;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// Drives the engineering column's totals and Δv budget strip (vehicle-assembly UX §2.1, §8, §14): every value with its unit
    /// and conditions, <c>—</c> in an empty hall; the strip's legs to scale with the stages under them and the shortfall
    /// hatched. Updates when the read model's revision changes; totals follow a tweak preview live.
    /// </summary>
    public sealed class EngineeringPresenter : IFramePresenter
    {
        readonly AssemblyScreenView _view;
        readonly AssemblyReadouts _readouts;
        readonly FormattedValue[] _fields = new FormattedValue[8];
        readonly FormattedValue _a = new FormattedValue();
        readonly FormattedValue _b = new FormattedValue();
        readonly StringBuilder _tooltip = new StringBuilder(64);

        EngineeringView _panel;
        int _revision = -1;

        public EngineeringPresenter(AssemblyScreenView view, AssemblyReadouts readouts)
        {
            _view = view;
            _readouts = readouts;
            for (int i = 0; i < _fields.Length; i++)
            {
                _fields[i] = new FormattedValue();
            }
        }

        public void Present(float frameSeconds)
        {
            if (_panel == null)
            {
                if (!_view.TryBind())
                {
                    return;
                }

                _panel = _view.Engineering;
            }

            IAssemblyScreenModel model = _readouts.Model;
            if (model.Revision == _revision)
            {
                return;
            }

            _revision = model.Revision;
            ShowTotals(model);
            ShowBudget(model);
        }

        void ShowTotals(IAssemblyScreenModel model)
        {
            IUnitFormatter f = _readouts.Format;
            bool has = model.HasVehicle && model.Readout != null;
            bool hasGeometry = has && model.Readout.Geometry != null;
            bool hasTwr = has && model.Stages.LiftOffStage >= 0;
            if (has)
            {
                StagePerformance stages = model.Stages;
                f.Mass(stages.MassWet, Field(VehicleField.MassWet));
                f.Mass(stages.MassDry, Field(VehicleField.MassDry));
                f.Count(model.Readout.PartCount, Field(VehicleField.PartCount));
                f.DeltaV(stages.DeltaVAsConfigured, Field(VehicleField.DeltaV));
                f.DeltaV(stages.DeltaVVacuum, Field(VehicleField.DeltaVVacuum));
                f.Ratio(stages.LiftOffTwr, Field(VehicleField.LiftOffTwr));
            }

            if (hasGeometry)
            {
                f.Length(model.Readout.Geometry.Height, Field(VehicleField.Height));
                f.Length(model.Readout.Geometry.MaxDiameter, Field(VehicleField.Diameter));
            }

            Show(VehicleField.MassWet, has, "wet");
            Show(VehicleField.MassDry, has, "dry");
            Show(VehicleField.Height, hasGeometry, string.Empty);
            Show(VehicleField.Diameter, hasGeometry, "max");
            Show(VehicleField.PartCount, has, has ? "of " + model.Readout.PartLimit : string.Empty);
            Show(VehicleField.DeltaV, has, "as configured");
            Show(VehicleField.DeltaVVacuum, has, "vac");
            Show(VehicleField.LiftOffTwr, hasTwr, "lift-off Earth SL");
            _panel.SetStale(model.IsPreviewing);
        }

        FormattedValue Field(VehicleField field) => _fields[(int)field];

        /// <summary>Shows a field's formatted value with its unit and conditions, or the dash.</summary>
        void Show(VehicleField field, bool known, string conditions)
        {
            if (!known)
            {
                _panel.SetField(field, FormattedValue.Unknown, string.Empty);
                return;
            }

            FormattedValue value = _fields[(int)field];
            string unit = field == VehicleField.DeltaV || field == VehicleField.DeltaVVacuum ? "m/s"
                : value.Unit;
            _panel.SetField(field, value.Text, unit.Length == 0 ? conditions : conditions.Length == 0 ? unit : unit + " " + conditions);
        }

        void ShowBudget(IAssemblyScreenModel model)
        {
            BudgetStrip budget = model.Budget;
            if (!budget.HasTarget)
            {
                _panel.SetBudgetHeader("BUDGET  no target", string.Empty, false, string.Empty);
                _panel.BeginStrip(0f, 0f, 0, 0);
                _panel.CommitStrip();
                return;
            }

            IUnitFormatter f = _readouts.Format;
            string title = "BUDGET  " + budget.TargetName + (budget.IsEstimate ? "  est." : string.Empty);
            string verdict;
            if (!model.HasVehicle)
            {
                verdict = FormattedValue.Unknown;
            }
            else if (model.Readout != null && model.Readout.Budget != null && model.Readout.Budget.BeyondEstimate)
            {
                verdict = AssemblyText.AscentBeyondEstimate;
            }
            else if (budget.Shortfall > 0)
            {
                f.DeltaV(budget.Shortfall, _a);
                verdict = "short " + _a.Text + " m/s";
            }
            else
            {
                f.DeltaV(budget.Margin, _a);
                verdict = "margin +" + _a.Text + " m/s";
            }

            f.DeltaV(budget.Required, _a);
            _panel.SetBudgetHeader(title, verdict, model.HasVehicle && budget.Shortfall > 0, "required " + _a.Text + " m/s");

            _panel.BeginStrip((float)budget.AvailableEnd, (float)budget.RequiredEnd, budget.Legs.Count, budget.Stages.Count);
            for (int i = 0; i < budget.Legs.Count; i++)
            {
                BudgetLegRow leg = budget.Legs[i];
                f.DeltaV(leg.DeltaV, _a);
                string label = (leg.LegId.Length <= 4 ? leg.LegId.ToUpperInvariant() : leg.Name) + " " + _a.Text;
                _panel.SetLeg(i, (float)leg.Start, (float)leg.Width, label, Tooltip(leg), leg.Shortfall > 0);
            }

            for (int i = 0; i < budget.Stages.Count; i++)
            {
                BudgetStageSegment stage = budget.Stages[i];
                f.DeltaV(stage.DeltaV, _a);
                _panel.SetStage(i, (float)stage.Start, (float)stage.Width, "S" + (stage.StageIndex + 1) + " " + _a.Text);
            }

            _panel.CommitStrip();
        }

        /// <summary>The target's loss model for the leg <paramref name="legId"/> (the one home of its numbers).</summary>
        AscentLossModel AscentLoss(string legId)
        {
            MissionTargetDefinition target = _readouts.Model.Target;
            for (int i = 0; target != null && i < target.Legs.Count; i++)
            {
                if (target.Legs[i].Id == legId)
                {
                    return target.Legs[i].AscentLoss;
                }
            }

            return AscentLossModel.None;
        }

        string Tooltip(BudgetLegRow leg)
        {
            _tooltip.Clear();
            _readouts.Format.DeltaV(leg.DeltaV, _a);
            _tooltip.Append(leg.Name).Append(": ").Append(_a.Text).Append(" m/s");
            if (leg.StageIndices.Count > 0)
            {
                _tooltip.Append(" - flown by");
                for (int s = 0; s < leg.StageIndices.Count; s++)
                {
                    _tooltip.Append(" S").Append(leg.StageIndices[s] + 1);
                }
            }

            if (leg.Shortfall > 0)
            {
                _readouts.Format.DeltaV(leg.Shortfall, _a);
                _tooltip.Append(" - ").Append(_a.Text).Append(" m/s short");
            }

            if (leg.DeltaV <= 0)
            {
                _tooltip.Append(" (aerobraking: no Δv)");
            }

            if (leg.LegId == MissionTargetCatalog.AscentLegId)
            {
                AscentLossModel loss = AscentLoss(leg.LegId);
                _readouts.Format.DeltaV(loss.Coefficient, _a);
                _readouts.Format.DeltaV(loss.Offset, _b);
                _tooltip.Append(" - orbital speed less the launch site's rotation, plus gravity, steering and drag estimated from the lift-off TWR (")
                    .Append(_a.Text).Append("/TWR - ").Append(_b.Text).Append(" m/s, a fit through the stock vehicles as flown, about ±")
                    .Append(System.Math.Round(loss.Uncertainty * 100.0).ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(" %);")
                    .Append(" stages through the air carry their back-pressure along the reference ascent, fairings go early in the burn");
            }

            return _tooltip.ToString();
        }
    }
}
