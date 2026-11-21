using Spatium.Core.Bodies;
using Spatium.Core.Planning;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The node panel's RESULT rows (planning UX §3.4): from Core's <see cref="NodeResult"/> for the selected node — an encounter
    /// gives <c>SOI Moon in 2d 14h</c>, <c>Pe 112.4 km (Moon)  Inc 168.4 deg retrograde</c>, <c>v∞</c> and
    /// <c>Return Pe 48 km (Earth) - free return</c> (only with γ at entry inside the corridor; otherwise "returns to atmosphere
    /// (too steep / too shallow)" or "no return"); an impact <c>Impact (Moon) in 2d 16h</c> (warning); no encounter the
    /// closest approach; a closed orbit <c>Ap</c>/<c>Pe</c>/<c>Inc</c>; an open one <c>v∞</c>. Every value has its unit and body.
    /// The quoted values are formatted every frame (no allocation when unchanged); the rows are rebuilt only when one changed.
    /// </summary>
    public sealed class NodeResultRows
    {
        public const int Count = 4;

        const int Invalid = 1, Impact = 2, Encounter = 3, Approach = 4, Closed = 5, Open = 6;

        readonly IUnitFormatter _format;
        readonly string[] _rows = { string.Empty, string.Empty, string.Empty, string.Empty };
        readonly FormattedValue _a = new FormattedValue(), _b = new FormattedValue(), _c = new FormattedValue(), _d = new FormattedValue();
        readonly FormattedValue _e = new FormattedValue(), _f = new FormattedValue(), _g = new FormattedValue();
        int _shape;
        BodyId _body, _returnBody;
        bool _retrograde, _return, _exit;
        EntryCorridorFit _fit;

        public NodeResultRows(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary>Row <paramref name="index"/>'s text (empty when unused).</summary>
        public string Row(int index) => _rows[index];

        /// <summary>The impact row is first (warning colour).</summary>
        public bool ImpactFirst => _shape == Impact;

        /// <summary>Refreshes the rows; true when any text changed.</summary>
        public bool Update(NodeResult result, double now, IBodyCatalog bodies)
        {
            EncounterReadout e = result.Encounter;
            int shape = !result.Reached ? Invalid
                : e.Kind == EncounterKind.Impact ? Impact
                : e.Kind == EncounterKind.SphereOfInfluence ? Encounter
                : e.Kind == EncounterKind.ClosestApproach ? Approach
                : result.IsClosed ? Closed : Open;
            BodyId body = e.Body.IsNone ? result.Body : e.Body;
            bool exit = !double.IsNaN(e.SoiExitTime);
            bool changed = shape != _shape || body != _body || e.ReturnBody != _returnBody || e.IsRetrograde != _retrograde
                           || e.HasReturn != _return || e.ReturnEntryCorridor != _fit || exit != _exit;
            _shape = shape;
            _body = body;
            _returnBody = e.ReturnBody;
            _retrograde = e.IsRetrograde;
            _return = e.HasReturn;
            _fit = e.ReturnEntryCorridor;
            _exit = exit;

            switch (shape)
            {
                case Impact:
                    changed |= _format.TimeTo(e.ImpactTime - now, _a) | _format.Distance(e.PeriapsisAltitude, _b);
                    break;
                case Encounter:
                    changed |= _format.TimeTo(e.SoiEntryTime - now, _a) | _format.Distance(e.PeriapsisAltitude, _b) | _format.Inclination(e.Inclination, _c)
                               | _format.Speed(e.VInfinity, _d) | _format.Distance(e.ReturnPeriapsisAltitude, _e) | _format.TimeTo(e.SoiExitTime - now, _f);
                    break;
                case Approach:
                    changed |= _format.Distance(e.ClosestDistance, _a) | _format.TimeTo(e.ClosestTime - now, _b)
                               | _format.Distance(result.ApoapsisAltitude, _c) | _format.Distance(result.PeriapsisAltitude, _d);
                    break;
                case Closed:
                    changed |= _format.Distance(result.ApoapsisAltitude, _c) | _format.Distance(result.PeriapsisAltitude, _d)
                               | _format.Inclination(result.Inclination, _g);
                    break;
                case Open:
                    changed |= _format.Speed(result.VInfinity, _a) | _format.Distance(result.PeriapsisAltitude, _d) | _format.Inclination(result.Inclination, _g);
                    break;
            }

            if (!changed)
            {
                return false;
            }

            string name = Name(bodies, body);
            string own = Name(bodies, result.Body);
            switch (shape)
            {
                case Invalid:
                    Set(PlanningText.Invalid(string.Empty, string.Empty), string.Empty, string.Empty, string.Empty);
                    break;
                case Impact:
                    Set("Impact (" + name + ") in " + _a.Text, "Pe " + _b.Text + " " + _b.Unit + " (" + name + ")", string.Empty, string.Empty);
                    break;
                case Encounter:
                    Set(PlanningText.Soi + " " + name + " in " + _a.Text,
                        "Pe " + _b.Text + " " + _b.Unit + " (" + name + ")   Inc " + _c.Text + " " + _c.Unit + (e.IsRetrograde ? PlanningText.Retrograde : string.Empty),
                        PlanningText.VInfinity + " " + _d.Text + " " + _d.Unit + (exit ? "   " + PlanningText.SoiExit + " in " + _f.Text : string.Empty),
                        e.HasReturn
                            ? "Return Pe " + _e.Text + " " + _e.Unit + " (" + Name(bodies, e.ReturnBody) + ")" + PlanningText.ReturnFit(e.ReturnEntryCorridor)
                            : string.Empty);
                    break;
                case Approach:
                    Set("CA " + _a.Text + " " + _a.Unit + " (" + name + ") in " + _b.Text, Apsides(own), string.Empty, string.Empty);
                    break;
                case Closed:
                    Set(Apsides(own), "Inc " + _g.Text + " " + _g.Unit + " (" + own + ")", string.Empty, string.Empty);
                    break;
                default:
                    Set(PlanningText.VInfinity + " " + _a.Text + " " + _a.Unit + " (" + own + ")", "Pe " + _d.Text + " " + _d.Unit + " (" + own + ")   Inc " + _g.Text + " " + _g.Unit,
                        string.Empty, string.Empty);
                    break;
            }

            return true;
        }

        string Apsides(string body) => "Ap " + _c.Text + " " + _c.Unit + "   Pe " + _d.Text + " " + _d.Unit + " (" + body + ")";

        void Set(string a, string b, string c, string d)
        {
            _rows[0] = a;
            _rows[1] = b;
            _rows[2] = c;
            _rows[3] = d;
        }

        static string Name(IBodyCatalog bodies, BodyId body) => !body.IsNone && bodies.Contains(body) ? bodies.Get(body).Name : PlanningText.Missing;
    }
}
