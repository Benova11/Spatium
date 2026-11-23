using Spatium.Core.Assembly;
using Spatium.Core.Flight;
using Spatium.Core.Power;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>What the capsule's battery says about dropping the stage the staging prompt offers (UX living-vehicle §6.2).</summary>
    public enum SeparationVerdictKind
    {
        /// <summary>No capsule-alone separation in question (the prompt keeps its gate-B1 words).</summary>
        None = 0,
        /// <summary>The capsule's battery lasts through the recovery wait: only the Δv left unused is news.</summary>
        Fine = 1,
        /// <summary>It reaches the interface but dies inside the recovery wait (caution).</summary>
        ShortOfRecovery = 2,
        /// <summary>It dies before the interface (warning).</summary>
        DeadBeforeInterface = 3,
    }

    /// <summary>The verdict and, for <see cref="SeparationVerdictKind.DeadBeforeInterface"/>, how long before the interface the bus fails, s.</summary>
    public readonly struct SeparationVerdict
    {
        public SeparationVerdict(SeparationVerdictKind kind, double deadBeforeInterface)
        {
            Kind = kind;
            DeadBeforeInterface = deadBeforeInterface;
        }

        public SeparationVerdictKind Kind { get; }
        public double DeadBeforeInterface { get; }
    }

    /// <summary>The jettison confirm's power verdict (UX §6.2): Core's capsule-alone forecast for the stage the prompt would drop.</summary>
    public interface ISeparationVerdictModel
    {
        SeparationVerdict Verdict { get; }

        /// <summary>Changes when the verdict does.</summary>
        int Revision { get; }
    }

    /// <summary>
    /// The reference <see cref="ISeparationVerdictModel"/>: while the prompt offers a jettison that leaves a capsule alone before an entry, Core's
    /// <see cref="ISeparationPowerReadouts"/> at the flight's timeline (the interface from the entry prediction; splashdown the timeline's entry
    /// duration later; the recovery wait), read a few times a second. Its state of charge after the wait under the floor is short of recovery;
    /// the bus failing before the interface, the worst.
    /// </summary>
    public sealed class SeparationVerdictModel : ISeparationVerdictModel, IFramePresenter
    {
        readonly IFlightHudModel _hud;
        readonly IEntryHudModel _entry;
        readonly ISeparationPowerReadouts _power;
        readonly MissionTimeline _timeline;
        readonly HudSettings _settings;
        readonly Spatium.Core.Simulation.IUniverseReader _universe;
        readonly PowerSettings _powerSettings;
        float _sinceRead = float.PositiveInfinity;

        public SeparationVerdictModel(IFlightHudModel hud, IEntryHudModel entry, ISeparationPowerReadouts power, MissionTimeline timeline, HudSettings settings,
            Spatium.Core.Simulation.IUniverseReader universe, PowerSettings powerSettings)
        {
            _hud = hud;
            _entry = entry;
            _power = power;
            _timeline = timeline;
            _settings = settings;
            _universe = universe;
            _powerSettings = powerSettings;
        }

        public SeparationVerdict Verdict { get; private set; }
        public int Revision { get; private set; }

        public void Present(float frameSeconds)
        {
            StagingNext next = _hud.Staging;
            bool question = _hud.HasVehicle && next.Kind == StagingKind.Jettison && next.DroppedStage >= 0 && next.NeedsConfirm && _entry.TimeToInterface > 0;
            if (!question)
            {
                Set(new SeparationVerdict(SeparationVerdictKind.None, double.NaN));
                _sinceRead = float.PositiveInfinity;
                return;
            }

            _sinceRead += frameSeconds;
            if (_sinceRead < _settings.SlowReadoutSeconds)
            {
                return;
            }

            _sinceRead = 0;
            double now = _universe.Time, interfaceTime = now + _entry.TimeToInterface, splash = interfaceTime + _timeline.EntryDuration;
            if (!_power.TryGetAfter(_universe.ActiveVehicleId, next.Activation, interfaceTime, splash, _timeline.RecoveryWait, out CapsuleAlonePower capsule))
            {
                Set(new SeparationVerdict(SeparationVerdictKind.None, double.NaN));
                return;
            }

            SeparationVerdictKind kind = capsule.BusDeadBeforeInterface ? SeparationVerdictKind.DeadBeforeInterface
                : capsule.RecoveryStateOfCharge < _powerSettings.Floor ? SeparationVerdictKind.ShortOfRecovery
                : SeparationVerdictKind.Fine;
            Set(new SeparationVerdict(kind, interfaceTime - (now + capsule.Endurance)));
        }

        void Set(SeparationVerdict verdict)
        {
            bool same = verdict.Kind == Verdict.Kind && (verdict.Kind != SeparationVerdictKind.DeadBeforeInterface
                                                         || System.Math.Abs(verdict.DeadBeforeInterface - Verdict.DeadBeforeInterface) < 30.0);
            if (!same)
            {
                Verdict = verdict;
                Revision++;
            }
        }
    }
}
