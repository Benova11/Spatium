using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Assembly
{
    /// <inheritdoc cref="IAssemblyScreenModel"/>
    /// <remarks>
    /// Polls <see cref="IVehicleDesignSource.Revision"/> once per frame (it runs in the hall's frame order before the UI's
    /// presenters). A changed revision or target runs Core's analysis (~9 ms for 300 parts) and checklist once; nothing else
    /// does. A tweak preview evaluates only <see cref="IDesignStagePerformance"/>. Nothing allocates on a quiet frame.
    /// </remarks>
    public sealed class AssemblyScreenModel : IAssemblyScreenModelControl, IFramePresenter
    {
        readonly IVehicleDesignSource _source;
        readonly IDesignAnalysis _analysis;
        readonly IDesignStagePerformance _performance;
        readonly IDesignChecklist _checklist;

        int _designRevision = int.MinValue;
        bool _stale = true;

        public AssemblyScreenModel(IVehicleDesignSource source, IDesignAnalysis analysis, IDesignStagePerformance performance, IDesignChecklist checklist)
        {
            _source = source;
            _analysis = analysis;
            _performance = performance;
            _checklist = checklist;
        }

        public int Revision { get; private set; }

        public VehicleDesign Design { get; private set; } = VehicleDesign.Empty(string.Empty);

        public bool HasVehicle => Design.RootInstanceId >= 0;

        public DesignReadout Readout { get; private set; }

        public StagePerformance Stages { get; private set; } = StagePerformance.Empty;

        public bool IsPreviewing { get; private set; }

        public DesignChecklist Checklist { get; private set; } = new DesignChecklist(null);

        public bool CanLaunch => HasVehicle && Checklist.CanLaunch;

        public ChecklistItem FirstBlocker { get; private set; }

        public MissionTargetDefinition Target { get; private set; } = MissionTargetDefinition.None;

        public IReadOnlyList<MissionTargetDefinition> Targets => MissionTargetCatalog.All;

        public BudgetStrip Budget { get; private set; } = BudgetStrip.None;

        public EditResult LastEdit { get; private set; }

        public int LastEditRevision { get; private set; }

        public int AnalysisCount { get; private set; }

        public void Present(float frameSeconds) => Refresh();

        /// <summary>Brings the read-outs up to date with the design and the target; analyses only when either changed.</summary>
        public void Refresh()
        {
            int revision = _source.Revision;
            if (revision == _designRevision && !_stale)
            {
                return;
            }

            if (revision != _designRevision)
            {
                // A committed edit (or an undo during a drag) ends any preview: the figures are the design's again.
                _designRevision = revision;
                Design = _source.Design;
                IsPreviewing = false;
            }

            _stale = false;
            Analyse();
        }

        public void SetTarget(MissionTargetDefinition target)
        {
            target = target ?? MissionTargetDefinition.None;
            if (ReferenceEquals(target, Target))
            {
                return;
            }

            Target = target;
            _stale = true;
            Refresh();
        }

        public void ShowPreview(VehicleDesign preview)
        {
            Stages = _performance.Evaluate(preview);
            IsPreviewing = true;
            Revision++;
        }

        public void EndPreview()
        {
            if (!IsPreviewing)
            {
                return;
            }

            IsPreviewing = false;
            Stages = Readout != null ? Readout.Performance : StagePerformance.Empty;
            Revision++;
        }

        public void RecordEdit(EditResult result)
        {
            LastEdit = result;
            LastEditRevision++;
            Revision++;
        }

        void Analyse()
        {
            Readout = _analysis.Analyse(Design, Target);
            AnalysisCount++;
            Checklist = _checklist.Evaluate(Readout) ?? new DesignChecklist(null);
            Stages = Readout.Performance;
            FirstBlocker = null;
            for (int i = 0; i < Checklist.Items.Count; i++)
            {
                if (Checklist.Items[i].Severity == CheckSeverity.Blocker)
                {
                    FirstBlocker = Checklist.Items[i];
                    break;
                }
            }

            Budget = BudgetStripBuilder.Build(Readout.Budget, Readout.Performance);
            Revision++;
        }
    }
}
