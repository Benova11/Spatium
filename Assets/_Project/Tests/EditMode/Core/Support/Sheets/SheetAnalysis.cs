using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.AssemblyModel;

namespace Spatium.Tests.EditMode.Core.Support.Sheets
{
    /// <summary>A sheet design's numbers as the hall's analysis gives them (test data).</summary>
    public sealed class HallNumbers
    {
        public double LiftOffMass, LiftOffTwr, DeltaV, Required, Margin, WorstPredicted, HallPayload = double.NaN;
        public string WorstJoint = "";
        public readonly List<double> StageTwr = new List<double>(), StageDv = new List<double>(), StageMass = new List<double>(), StageBurnoutMass = new List<double>();

        /// <summary>Per-part-id strength factors that bring every predicted joint to the design limit (empty: the stock parts hold).</summary>
        public readonly Dictionary<string, double> Strength = new Dictionary<string, double>();
    }

    /// <summary>The hall's analysis of sheet designs (the test assembly rig), and the payload at a given hall margin.</summary>
    public static class SheetAnalysis
    {
        /// <summary>The design limit a sized structure is brought to (1 / the ultimate factor 1.4).</summary>
        public const double DesignLimit = 1.0 / 1.4;

        public static HallNumbers Analyse(SheetDesign d)
        {
            PartCatalog catalog = SheetBuilder.Catalog(d.Payload);
            var rig = new AssemblyRig(catalog);
            VehicleBlueprint blueprint = SheetBuilder.Build(d, catalog);
            DesignReadout readout = rig.Analysis.Analyse(rig.Converter.FromBlueprint(blueprint), rig.Targets.LowOrbit);
            var n = new HallNumbers
            {
                LiftOffMass = readout.Performance.MassWet,
                LiftOffTwr = readout.Performance.LiftOffTwr,
                DeltaV = readout.Budget.Available,
                Required = readout.Budget.Required,
                Margin = readout.Budget.Margin,
            };
            foreach (StageReadout stage in readout.Performance.Stages)
            {
                if (stage.IsPropulsive && stage.DeltaV > 0)
                {
                    n.StageTwr.Add(stage.TwrIgnition);
                    n.StageDv.Add(stage.DeltaV);
                    n.StageMass.Add(stage.MassAtIgnition);
                    n.StageBurnoutMass.Add(stage.MassAtBurnout);
                }
            }

            var byId = new Dictionary<int, string>();
            foreach (PartPlacement p in blueprint.Parts)
            {
                byId[p.InstanceId] = p.PartId;
            }

            foreach (ConnectionPrediction c in readout.Connections)
            {
                if (c.WorstUtilisation > n.WorstPredicted)
                {
                    n.WorstPredicted = c.WorstUtilisation;
                    n.WorstJoint = byId[c.ParentInstanceId] + "→" + byId[c.ChildInstanceId];
                }

                if (c.WorstUtilisation > 0.9 * DesignLimit)
                {
                    double k = 1.1 * c.WorstUtilisation / DesignLimit;
                    foreach (string id in new[] { byId[c.ParentInstanceId], byId[c.ChildInstanceId] })
                    {
                        n.Strength[id] = System.Math.Max(k, n.Strength.TryGetValue(id, out double was) ? was : 1.0);
                    }
                }
            }

            return n;
        }

        /// <summary>The payload at which the hall's LEO margin is zero, kg.</summary>
        public static double HallPayload(SheetDesign d) => PayloadForMargin(d, 0.0);

        /// <summary>The payload at which the hall's LEO margin is <paramref name="margin"/> m/s (secant; 100 kg if even that is short), kg.</summary>
        public static double PayloadForMargin(SheetDesign d, double margin)
        {
            double p0 = System.Math.Max(100, d.Payload), m0 = Analyse(d.With(p0)).Margin - margin;
            double p1 = p0 + 5000, m1 = Analyse(d.With(p1)).Margin - margin;
            for (int i = 0; i < 12 && System.Math.Abs(m1) > 0.5; i++)
            {
                double p2 = p1 - m1 * (p1 - p0) / (m1 - m0);
                p0 = p1;
                m0 = m1;
                p1 = System.Math.Max(100, p2);
                m1 = Analyse(d.With(p1)).Margin - margin;
                if (p1 <= 100 && m1 < 0)
                {
                    return 100;
                }
            }

            return p1;
        }
    }
}
