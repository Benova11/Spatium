using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Assembly
{
    /// <inheritdoc cref="IAssemblyScreenModel"/>
    /// <remarks>
    /// Polls <see cref="IVehicleDesignSource.Revision"/> once per frame (it runs in the hall's frame order before the UI's
    /// presenters). A changed revision or target runs Core's analysis (~9 ms for 300 parts) and checklist once; nothing else
    /// does — the launch verdict is judged from that checklist (<see cref="ILaunchReadiness"/>), not from a second analysis.
    /// A tweak preview evaluates only <see cref="IDesignStagePerformance"/>. Nothing allocates on a quiet frame.
    /// </remarks>
    public sealed class AssemblyScreenModel : IAssemblyScreenModelControl, IFramePresenter
    {
        readonly IVehicleDesignSource _source;
        readonly IDesignAnalysis _analysis;
        readonly IDesignStagePerformance _performance;
        readonly IDesignChecklist _checklist;
        readonly ILaunchReadiness _readiness;
        readonly MissionTargetCatalog _targets;

        int _designRevision = int.MinValue;
        bool _stale = true;
        bool _judge;

        public AssemblyScreenModel(IVehicleDesignSource source, IDesignAnalysis analysis, IDesignStagePerformance performance, IDesignChecklist checklist,
            ILaunchReadiness readiness, MissionTargetCatalog targets)
        {
            _readiness = readiness;
            _targets = targets;
            _source = source;
            _analysis = analysis;
            _performance = performance;
            _checklist = checklist;
            Target = targets.Default;
        }

        public int Revision { get; private set; }

        public VehicleDesign Design { get; private set; } = VehicleDesign.Empty(string.Empty);

        public bool HasVehicle => Design.RootInstanceId >= 0;

        public DesignReadout Readout { get; private set; }

        public StagePerformance Stages { get; private set; } = StagePerformance.Empty;

        public bool IsPreviewing { get; private set; }

        public DesignChecklist Checklist { get; private set; } = new DesignChecklist(null);

        public LaunchVerdict LaunchVerdict { get; private set; } = new LaunchVerdict(LaunchRefusal.EmptyHall, null);

        public bool CanLaunch => LaunchVerdict.IsAllowed;

        public ChecklistItem FirstBlocker { get; private set; }

        public MissionTargetDefinition Target { get; private set; }

        public IReadOnlyList<MissionTargetDefinition> Targets => _targets.All;

        public MissionTargetDefinition DefaultTarget => _targets.Default;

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
                _judge = true;
            }

            _stale = false;
            Analyse();
            if (_judge)
            {
                // Launch readiness has one home (Core's ILaunchReadiness); judged once per design from this checklist (no blocker
                // depends on the target), not from a second analysis.
                _judge = false;
                LaunchVerdict = _readiness.Check(Design, Checklist);
                FirstBlocker = FirstBlockerOf(LaunchVerdict.Checklist);
            }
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

        static ChecklistItem FirstBlockerOf(DesignChecklist checklist)
        {
            for (int i = 0; checklist != null && i < checklist.Items.Count; i++)
            {
                if (checklist.Items[i].Severity == CheckSeverity.Blocker)
                {
                    return checklist.Items[i];
                }
            }

            return null;
        }

        void Analyse()
        {
            Readout = _analysis.Analyse(Design, Target);
            AnalysisCount++;
            Checklist = _checklist.Evaluate(Readout) ?? new DesignChecklist(null);
            Stages = Readout.Performance;
            Budget = BudgetStripBuilder.Build(Readout.Budget, Readout.Performance);
            Revision++;
        }
    }
}
