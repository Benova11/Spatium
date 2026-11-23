using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Mission;
using Spatium.Core.Power;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>One RCS host's use for the summary: its stage label, kg used, kg loaded.</summary>
    public readonly struct SummaryRcsUse
    {
        public SummaryRcsUse(string label, double used, double loaded)
        {
            Label = label;
            Used = used;
            Loaded = loaded;
        }

        public string Label { get; }
        public double Used { get; }
        public double Loaded { get; }
    }

    /// <summary>
    /// The mission summary's systems lines (UX living-vehicle §10): Core's mission record (<see cref="MissionSystemsRecord"/>) with the RCS hosts
    /// named and the state of charge after the recovery wait estimated from the end (Core's capsule-alone forecast) — read once when the summary
    /// opens. SI; never formatted here.
    /// </summary>
    public interface IMissionSystemsSummary
    {
        MissionSystemsRecord Systems { get; }

        /// <summary>The mission's lift-off (T+ 0), s.</summary>
        double LaunchTime { get; }

        /// <summary>The state of charge after the recovery wait from the end, 0..1 (NaN: no estimate); the wait, s.</summary>
        double RecoveryStateOfCharge { get; }
        double RecoveryWait { get; }

        IReadOnlyList<SummaryRcsUse> Rcs { get; }
    }

    /// <inheritdoc cref="IMissionSystemsSummary"/>
    public sealed class MissionSystemsSummary : IMissionSystemsSummary, IFramePresenter
    {
        readonly IMissionSummaryModel _summary;
        readonly ISystemsReadModel _systems;
        readonly ISeparationPowerReadouts _power;
        readonly MissionTimeline _timeline;
        readonly HudSources _sources;
        readonly List<SummaryRcsUse> _rcs = new List<SummaryRcsUse>();
        bool _shown;

        public MissionSystemsSummary(IMissionSummaryModel summary, ISystemsReadModel systems, ISeparationPowerReadouts power, MissionTimeline timeline,
            HudSources sources)
        {
            _summary = summary;
            _systems = systems;
            _power = power;
            _timeline = timeline;
            _sources = sources;
        }

        public MissionSystemsRecord Systems => _summary.Record.Systems;
        public double LaunchTime => _sources.Mission.LaunchTime;
        public double RecoveryStateOfCharge { get; private set; } = double.NaN;
        public double RecoveryWait => _timeline.RecoveryWait;
        public IReadOnlyList<SummaryRcsUse> Rcs => _rcs;

        public void Present(float frameSeconds)
        {
            bool shown = _summary.Shown;
            if (shown == _shown)
            {
                return;
            }

            _shown = shown;
            if (!shown)
            {
                return;
            }

            MissionRecord record = _summary.Record;
            _rcs.Clear();
            foreach (MissionRcsUse use in record.Systems.Rcs)
            {
                _rcs.Add(new SummaryRcsUse(_systems.PartLabel(use.PartInstanceId), use.Used, use.Loaded));
            }

            // The whole vehicle kept (activation −1 drops nothing), from now: its state of charge after the recovery wait on its recovery load.
            double now = _systems.ReadTime;
            RecoveryStateOfCharge = _power.TryGetAfter(record.Vehicle, -1, now, now, _timeline.RecoveryWait, out CapsuleAlonePower capsule)
                ? capsule.RecoveryStateOfCharge
                : double.NaN;
        }
    }
}
