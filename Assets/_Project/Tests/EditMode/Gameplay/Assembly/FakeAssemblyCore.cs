using Spatium.Core.Assembly;

namespace Spatium.Tests.EditMode.Gameplay.Assembly
{
    /// <summary>
    /// Test double for the Core sources the assembly screen's read model polls: a design with a revision, an analysis that
    /// counts its runs and returns the read-out the test set, a stage evaluation for previews, and a checklist the test set.
    /// </summary>
    public sealed class FakeAssemblyCore : IVehicleDesignSource, IDesignAnalysis, IDesignStagePerformance, IDesignChecklist
    {
        public VehicleDesign Design { get; private set; } = VehicleDesign.Empty("test");

        public int Revision { get; private set; }

        /// <summary>The read-out the next analyses return (its design is replaced by the analysed one).</summary>
        public DesignReadout Readout { get; set; }

        /// <summary>The checklist every evaluation returns.</summary>
        public DesignChecklist Checklist { get; set; } = new DesignChecklist(null);

        /// <summary>What a preview evaluation returns.</summary>
        public StagePerformance PreviewStages { get; set; } = StagePerformance.Empty;

        public int AnalysisRuns { get; private set; }

        public MissionTargetDefinition LastTarget { get; private set; }

        /// <summary>Replaces the design (a committed edit): the revision moves.</summary>
        public void Edit(VehicleDesign design)
        {
            Design = design;
            Revision++;
        }

        public DesignReadout Analyse(VehicleDesign design, MissionTargetDefinition target)
        {
            AnalysisRuns++;
            LastTarget = target;
            DesignReadout r = Readout;
            return r == null
                ? new DesignReadout(design, design.ConnectedPartCount, 300, null, null, null, null, null, null)
                : new DesignReadout(design, r.PartCount, r.PartLimit, r.Geometry, r.Performance, r.Centres, r.LoadCases, r.Connections, r.Budget);
        }

        public StagePerformance Evaluate(VehicleDesign design) => PreviewStages;

        public StagePerformance Evaluate(DesignVehicle vehicle) => PreviewStages;

        public DesignChecklist Evaluate(DesignReadout readout) => Checklist;
    }
}
