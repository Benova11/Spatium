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
    }

    /// <summary>The hall's analysis of sheet designs on the stock parts (the test assembly rig), and the payload at a given hall margin.</summary>
    public static class SheetAnalysis
    {
        public static HallNumbers Analyse(SheetDesign d)
        {
            // On the stock parts, as the spike analysed them (the designs' payloads are solved by these numbers).
            Spatium.Core.Sheets.SheetVehicle vehicle = TestSheets.BuildStock(d);
            var rig = new AssemblyRig(vehicle.Parts);
            VehicleBlueprint blueprint = vehicle.Blueprint;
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
