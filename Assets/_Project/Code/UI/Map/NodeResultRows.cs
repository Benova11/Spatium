using Spatium.Core.Bodies;
using Spatium.Core.Planning;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The node panel's RESULT rows (planning UX §3.4): from Core's <see cref="NodeResult"/> for the selected node — an encounter
    /// gives <c>SOI Moon in 2d 14h</c>, <c>Pe 112.4 km (Moon)  Inc 168.4 deg retrograde</c>, <c>v∞</c> and
    /// <c>Return Pe 48 km (Earth) - free return</c>; an impact <c>Impact (Moon) in 2d 16h</c> (warning); no encounter the
    /// closest approach; a closed orbit <c>Ap</c>/<c>Pe</c>/<c>Inc</c>; an open one <c>v∞</c>. Every value has its unit and body.
    /// Strings are rebuilt only when a quoted value changed.
    /// </summary>
    public sealed class NodeResultRows
    {
        public const int Count = 4;

        readonly IUnitFormatter _format;
        readonly string[] _rows = { string.Empty, string.Empty, string.Empty, string.Empty };
        readonly FormattedValue _a = new FormattedValue(), _b = new FormattedValue(), _c = new FormattedValue(), _d = new FormattedValue();
        readonly FormattedValue _e = new FormattedValue(), _f = new FormattedValue(), _g = new FormattedValue();
        int _key = int.MinValue;

        public NodeResultRows(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary>Row <paramref name="index"/>'s text (empty when unused).</summary>
        public string Row(int index) => _rows[index];

        /// <summary>The impact row is first (warning colour).</summary>
        public bool ImpactFirst { get; private set; }

        /// <summary>Refreshes the rows; true when any text changed.</summary>
        public bool Update(NodeResult result, double now, IBodyCatalog bodies)
        {
            EncounterReadout e = result.Encounter;
            int shape = !result.Reached ? 1
                : e.Kind == EncounterKind.Impact ? 2
                : e.Kind == EncounterKind.SphereOfInfluence ? 3
                : e.Kind == EncounterKind.ClosestApproach ? 4
                : result.IsClosed ? 5 : 6;
            int key = shape * 64 + (e.IsRetrograde ? 1 : 0) + (e.HasReturn ? 2 : 0) + (e.IsFreeReturn ? 4 : 0) + (int)e.Body.GetHashCode() % 8 * 8;
            bool changed = key != _key;
            _key = key;
            string body = Name(bodies, e.Body.IsNone ? result.Body : e.Body);
            ImpactFirst = shape == 2;
            switch (shape)
            {
                case 1:
                    return Set(changed, PlanningText.Invalid(string.Empty, string.Empty), string.Empty, string.Empty, string.Empty);
                case 2:
                    changed |= _format.TimeTo(e.ImpactTime - now, _a);
                    changed |= _format.Distance(e.PeriapsisAltitude, _b);
                    return Set(changed, "Impact (" + body + ") in " + _a.Text, "Pe " + _b.Text + " " + _b.Unit + " (" + body + ")", string.Empty, string.Empty);
                case 3:
                    changed |= _format.TimeTo(e.SoiEntryTime - now, _a);
                    changed |= _format.Distance(e.PeriapsisAltitude, _b);
                    changed |= _format.Inclination(e.Inclination, _c);
                    changed |= _format.Speed(e.VInfinity, _d);
                    changed |= _format.Distance(e.ReturnPeriapsisAltitude, _e);
                    changed |= _format.TimeTo(e.SoiExitTime - now, _f);
                    return Set(changed,
                        PlanningText.Soi + " " + body + " in " + _a.Text,
                        "Pe " + _b.Text + " " + _b.Unit + " (" + body + ")   Inc " + _c.Text + " " + _c.Unit + (e.IsRetrograde ? PlanningText.Retrograde : string.Empty),
                        PlanningText.VInfinity + " " + _d.Text + " " + _d.Unit + (double.IsNaN(e.SoiExitTime) ? string.Empty : "   " + PlanningText.SoiExit + " in " + _f.Text),
                        e.HasReturn
                            ? "Return Pe " + _e.Text + " " + _e.Unit + " (" + Name(bodies, e.ReturnBody) + ")" + (e.IsFreeReturn ? PlanningText.FreeReturn : PlanningText.NoReturn)
                            : string.Empty);
                case 4:
                    changed |= _format.Distance(e.ClosestDistance, _a);
                    changed |= _format.TimeTo(e.ClosestTime - now, _b);
                    changed |= _format.Distance(result.ApoapsisAltitude, _c);
                    changed |= _format.Distance(result.PeriapsisAltitude, _d);
                    return Set(changed, "CA " + _a.Text + " " + _a.Unit + " (" + body + ") in " + _b.Text,
                        Apsides(result, bodies), string.Empty, string.Empty);
                case 5:
                    changed |= _format.Distance(result.ApoapsisAltitude, _c);
                    changed |= _format.Distance(result.PeriapsisAltitude, _d);
                    changed |= _format.Inclination(result.Inclination, _g);
                    return Set(changed, Apsides(result, bodies), "Inc " + _g.Text + " " + _g.Unit + " (" + Name(bodies, result.Body) + ")", string.Empty, string.Empty);
                default:
                    changed |= _format.Speed(result.VInfinity, _a);
                    changed |= _format.Distance(result.PeriapsisAltitude, _d);
                    changed |= _format.Inclination(result.Inclination, _g);
                    string own = Name(bodies, result.Body);
                    return Set(changed, PlanningText.VInfinity + " " + _a.Text + " " + _a.Unit + " (" + own + ")",
                        "Pe " + _d.Text + " " + _d.Unit + " (" + own + ")   Inc " + _g.Text + " " + _g.Unit, string.Empty, string.Empty);
            }
        }

        string Apsides(NodeResult result, IBodyCatalog bodies)
        {
            _format.Distance(result.ApoapsisAltitude, _c);
            _format.Distance(result.PeriapsisAltitude, _d);
            return "Ap " + _c.Text + " " + _c.Unit + "   Pe " + _d.Text + " " + _d.Unit + " (" + Name(bodies, result.Body) + ")";
        }

        bool Set(bool changed, string a, string b, string c, string d)
        {
            if (!changed)
            {
                return false;
            }

            _rows[0] = a;
            _rows[1] = b;
            _rows[2] = c;
            _rows[3] = d;
            return true;
        }

        static string Name(IBodyCatalog bodies, BodyId body) => !body.IsNone && bodies.Contains(body) ? bodies.Get(body).Name : PlanningText.Missing;
    }
}
