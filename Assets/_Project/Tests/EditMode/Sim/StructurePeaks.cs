using System.Collections.Generic;
using System.Text;
using Spatium.Core.Structure;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// Test instrumentation: per connection (keyed by its child part), the peak of each load component over a flight and
    /// the peak utilisation with the component that governed it — for the nominal-ascent load report.
    /// </summary>
    public sealed class StructurePeaks
    {
        readonly List<Entry> _entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary>Folds one step's loads in, at time <paramref name="t"/> from launch, s.</summary>
        public void Record(StructuralLoads loads, double t)
        {
            if (!loads.IsLoaded)
            {
                return;
            }

            for (int i = 0; i < loads.Count; i++)
            {
                ConnectionLoad load = loads[i];
                Entry entry = Find(load);
                entry.Compression = System.Math.Max(entry.Compression, load.Axial);
                entry.Tension = System.Math.Max(entry.Tension, -load.Axial);
                entry.Shear = System.Math.Max(entry.Shear, load.Shear);
                if (load.Bending > entry.Bending)
                {
                    entry.Bending = load.Bending;
                    entry.BendingTime = t;
                }

                entry.Torsion = System.Math.Max(entry.Torsion, load.Torsion);
                if (load.Utilisation > entry.Utilisation)
                {
                    entry.Utilisation = load.Utilisation;
                    entry.Governing = load.Governing;
                    entry.Time = t;
                }
            }
        }

        /// <summary>The highest peak utilisation over all connections.</summary>
        public double MaxUtilisation
        {
            get
            {
                double max = 0;
                foreach (Entry entry in _entries)
                {
                    max = System.Math.Max(max, entry.Utilisation);
                }

                return max;
            }
        }

        public string Table()
        {
            var table = new StringBuilder();
            table.AppendLine("connection (parent → child)                              | peak util | governing   |   at T+ s | max C kN | max T kN | max V kN | max M kN·m (at T+ s) | max Tq kN·m");
            foreach (Entry e in _entries)
            {
                table.AppendLine($"{e.Parent + " → " + e.Child + " #" + e.ChildId,-56} | {e.Utilisation * 100,8:F1}% | {e.Governing,-11} | {e.Time,9:F1} | " +
                                 $"{e.Compression / 1000,8:F0} | {e.Tension / 1000,8:F0} | {e.Shear / 1000,8:F1} | {e.Bending / 1000,10:F1} ({e.BendingTime,6:F1}) | {e.Torsion / 1000,10:F2}");
            }

            return table.ToString();
        }

        Entry Find(in ConnectionLoad load)
        {
            foreach (Entry entry in _entries)
            {
                if (entry.ChildId == load.ChildPartInstanceId)
                {
                    return entry;
                }
            }

            var created = new Entry { ChildId = load.ChildPartInstanceId, Child = load.ChildName, Parent = load.ParentName };
            _entries.Add(created);
            return created;
        }

        public sealed class Entry
        {
            public int ChildId;
            public string Child, Parent;
            public double Utilisation, Time, Compression, Tension, Shear, Bending, BendingTime, Torsion;
            public LoadComponent Governing;
        }
    }
}
