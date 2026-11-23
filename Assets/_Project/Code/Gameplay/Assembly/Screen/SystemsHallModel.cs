using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Bodies;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>One RCS host as the hall's SYSTEMS section names it: its stage's label (empty for the capsule's section) and its load, kg.</summary>
    public readonly struct SystemsHostRow
    {
        public SystemsHostRow(string stage, bool capsule, double kilograms)
        {
            Stage = stage;
            Capsule = capsule;
            Kilograms = kilograms;
        }

        /// <summary>The host's stage label (<c>S11 RETURN</c>, Core's <see cref="StageLabels"/>); empty when it flies with no engine.</summary>
        public string Stage { get; }

        /// <summary>The host flies in the capsule's section (a command module, no engine).</summary>
        public bool Capsule { get; }

        public double Kilograms { get; }
    }

    /// <summary>A systems checklist fact with its severity (Core's <see cref="SystemsCheckTable"/>) and the stage of the part it names (empty for none).</summary>
    public readonly struct SystemsCheckRow
    {
        public SystemsCheckRow(SystemsCheck check, CheckSeverity severity, string stage)
        {
            Check = check;
            Severity = severity;
            Stage = stage;
        }

        public SystemsCheck Check { get; }
        public CheckSeverity Severity { get; }
        public string Stage { get; }
    }

    /// <summary>
    /// The hall's SYSTEMS read model (UX living-vehicle §8): Core's <see cref="SystemsAnalysis"/> of the design for the selected target, its RCS hosts
    /// named by stage (in stage order, the capsule last), its checklist facts with their severity, and the numbers its words quote from Core (the
    /// power floor, the target's timeline, the body of its longest shadow). Polled by <see cref="Revision"/>.
    /// </summary>
    public interface ISystemsHallModel
    {
        int Revision { get; }
        bool HasVehicle { get; }
        SystemsAnalysis Analysis { get; }
        MissionTimeline Timeline { get; }

        /// <summary>The name of the body of the target's longest shadow (and farthest range); empty without a timeline.</summary>
        string Body { get; }

        IReadOnlyList<SystemsHostRow> Hosts { get; }
        IReadOnlyList<SystemsCheckRow> Checks { get; }
        int CautionCount { get; }
        int AdvisoryCount { get; }

        /// <summary>The power rules' levels (the floor a bus fails at), Core's one home.</summary>
        PowerSettings Power { get; }
    }

    /// <inheritdoc cref="ISystemsHallModel"/>
    /// <remarks>Analyses once per committed design or target change (it runs after <see cref="AssemblyScreenModel"/> in the hall's frame order); a quiet frame does nothing.</remarks>
    public sealed class SystemsHallModel : ISystemsHallModel, IFramePresenter
    {
        readonly IAssemblyScreenModel _screen;
        readonly IDesignVehicleBuilder _builder;
        readonly IVehicleSystemsAnalysis _analysis;
        readonly SystemsHallSources _sources;
        readonly List<SystemsHostRow> _hosts = new List<SystemsHostRow>();
        readonly List<SystemsCheckRow> _checks = new List<SystemsCheckRow>();
        readonly List<int> _order = new List<int>();
        VehicleDesign _design;
        MissionTargetDefinition _target;

        public SystemsHallModel(IAssemblyScreenModel screen, IDesignVehicleBuilder builder, IVehicleSystemsAnalysis analysis, SystemsHallSources sources)
        {
            _screen = screen;
            _builder = builder;
            _analysis = analysis;
            _sources = sources;
        }

        public int Revision { get; private set; }
        public bool HasVehicle { get; private set; }
        public SystemsAnalysis Analysis { get; private set; } = SystemsAnalysis.None;
        public MissionTimeline Timeline { get; private set; } = MissionTimeline.None;
        public string Body { get; private set; } = string.Empty;
        public IReadOnlyList<SystemsHostRow> Hosts => _hosts;
        public IReadOnlyList<SystemsCheckRow> Checks => _checks;
        public int CautionCount { get; private set; }
        public int AdvisoryCount { get; private set; }
        public PowerSettings Power => _sources.Power;

        public void Present(float frameSeconds)
        {
            if (ReferenceEquals(_design, _screen.Design) && ReferenceEquals(_target, _screen.Target))
            {
                return;
            }

            _design = _screen.Design;
            _target = _screen.Target;
            Analyse();
            Revision++;
        }

        void Analyse()
        {
            _hosts.Clear();
            _checks.Clear();
            _order.Clear();
            CautionCount = AdvisoryCount = 0;
            Timeline = _target?.Timeline ?? MissionTimeline.None;
            BodyId body = Timeline.ShadowBody;
            Body = !body.IsNone && _sources.Bodies.Contains(body) ? _sources.Bodies.Get(body).Name : string.Empty;
            DesignVehicle built = _screen.HasVehicle ? _builder.Build(_design) : null;
            HasVehicle = built != null && built.HasVehicle;
            if (!HasVehicle)
            {
                Analysis = SystemsAnalysis.None;
                return;
            }

            Analysis = _analysis.Analyse(built.Blueprint, _target);
            VehicleState vehicle = _builder.Instantiate(built);
            for (int i = 0; i < Analysis.RcsHosts.Count; i++)
            {
                RcsHostLoad host = Analysis.RcsHosts[i];
                PartStage stage = _sources.Stages.Of(vehicle, host.PartInstanceId);
                Insert(new SystemsHostRow(Label(vehicle, stage), stage.EngineActivation < 0 && stage.CommandSection, host.Kilograms),
                    stage.EngineActivation < 0 ? int.MaxValue : stage.EngineActivation);
            }

            for (int i = 0; i < Analysis.Checks.Count; i++)
            {
                SystemsCheck check = Analysis.Checks[i];
                CheckSeverity severity = SystemsCheckTable.SeverityOf(check.Kind);
                CautionCount += severity == CheckSeverity.Caution ? 1 : 0;
                AdvisoryCount += severity == CheckSeverity.Advisory ? 1 : 0;
                string stage = check.Part >= 0 ? Label(vehicle, _sources.Stages.Of(vehicle, check.Part)) : string.Empty;
                _checks.Add(new SystemsCheckRow(check, severity, stage));
            }
        }

        string Label(VehicleState vehicle, PartStage stage) =>
            stage.EngineActivation < 0 ? string.Empty : StageLabels.Of(stage.EngineActivation, _sources.Roles.RoleOf(vehicle, stage.EngineActivation));

        /// <summary>Keeps the hosts in stage order (the capsule's, with no engine, last).</summary>
        void Insert(SystemsHostRow row, int order)
        {
            int at = 0;
            while (at < _order.Count && _order[at] <= order)
            {
                at++;
            }

            _order.Insert(at, order);
            _hosts.Insert(at, row);
        }
    }

    /// <summary>What the hall's SYSTEMS model reads beside the design, as one dependency: stage roles, the stage a part flies with, bodies, the power levels.</summary>
    public sealed class SystemsHallSources
    {
        public SystemsHallSources(IStageRoles roles, IPartStages stages, IBodyCatalog bodies, PowerSettings power)
        {
            Roles = roles;
            Stages = stages;
            Bodies = bodies;
            Power = power;
        }

        public IStageRoles Roles { get; }
        public IPartStages Stages { get; }
        public IBodyCatalog Bodies { get; }
        public PowerSettings Power { get; }
    }
}
