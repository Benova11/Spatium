using System.Collections.Generic;
using Spatium.Core.Mission;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The crew-lost panel's read model (UX living-vehicle §6.4; the vehicle-lost panel's sibling): shown once the mission record holds the crew
    /// lost and the vehicle is not lost (vehicle lost wins), with Core's end-cause chain read into its facts — the loss and its cause, the bus's
    /// failure and its cause, CO₂ removal stopping, the supply that ran out — and the ways on (the newest checkpoint, the launch, the hall).
    /// Times are simulation seconds; never formatted here.
    /// </summary>
    public interface ICrewLostModel
    {
        bool Shown { get; }

        /// <summary>Changes each time the panel's facts change (opened, restored).</summary>
        int Serial { get; }

        CrewLossCause Cause { get; }
        double LostAt { get; }

        /// <summary>The bus's failure before the loss (NaN: none) and why.</summary>
        double BusDeadAt { get; }
        PowerShortfall BusCause { get; }

        /// <summary>CO₂ removal stopped (NaN: never): 0 the bus, 1 LiOH.</summary>
        double RemovalStoppedAt { get; }
        int RemovalCause { get; }

        /// <summary>The supply whose end the cause names ran out (LiOH for CO₂ by LiOH, O₂ for hypoxia, water for thirst); NaN: none.</summary>
        double SupplyOutAt { get; }

        int Crew { get; }
        string VehicleName { get; }

        /// <summary>The mission's lift-off (T+ 0), s.</summary>
        double LaunchTime { get; }

        /// <summary>The limits the cause line quotes (Core's): CO₂ incapacitation, O₂ incapacitation, Pa.</summary>
        double CarbonDioxideLimit { get; }
        double OxygenLimit { get; }

        /// <summary>The time without water that loses the crew (Core's), s.</summary>
        double WaterLimit { get; }

        bool TryGetCheckpoint(out Checkpoint checkpoint);
    }

    /// <inheritdoc cref="ICrewLostModel"/>
    public sealed class CrewLostModel : ICrewLostModel, IFramePresenter
    {
        readonly IMissionRecordReader _mission;
        readonly IFlightHudModel _hud;
        readonly IRevertCommands _reverts;
        readonly SystemsLevelRules _levels;
        readonly IMissionClock _clock;
        readonly HudSources _sources;
        int _events = -1;
        int _restores = -1;

        public CrewLostModel(IMissionRecordReader mission, IFlightHudModel hud, IRevertCommands reverts, SystemsLevelRules levels, HudSources sources)
        {
            _mission = mission;
            _hud = hud;
            _reverts = reverts;
            _levels = levels;
            _sources = sources;
            _clock = sources.Mission;
        }

        public bool Shown { get; private set; }
        public int Serial { get; private set; }
        public CrewLossCause Cause { get; private set; }
        public double LostAt { get; private set; } = double.NaN;
        public double BusDeadAt { get; private set; } = double.NaN;
        public PowerShortfall BusCause { get; private set; }
        public double RemovalStoppedAt { get; private set; } = double.NaN;
        public int RemovalCause { get; private set; }
        public double SupplyOutAt { get; private set; } = double.NaN;
        public int Crew { get; private set; }
        public string VehicleName => _hud.VehicleName;
        public double LaunchTime => _clock.LaunchTime;
        public double CarbonDioxideLimit => _levels.Life.CarbonDioxideLost;
        public double OxygenLimit => _levels.Life.OxygenLost;
        public double WaterLimit => _levels.Life.WaterLost;

        public bool TryGetCheckpoint(out Checkpoint checkpoint) => _reverts.TryGetCheckpoint(out checkpoint);

        public void Present(float frameSeconds)
        {
            MissionRecord record = _mission.Record;
            int restores = _sources.Restores.RestoreCount;
            bool lost = record.TryGetFirst(MissionEventKind.CrewLost, out _) && !_hud.VehicleLost;
            if (lost == Shown && record.SystemEvents.Count == _events && restores == _restores)
            {
                return;
            }

            _events = record.SystemEvents.Count;
            _restores = restores;
            Shown = lost;
            Serial++;
            if (lost)
            {
                Read(record);
            }
        }

        /// <summary>Core's chain (in time order) into the panel's facts: the last of each kind before the loss.</summary>
        void Read(MissionRecord record)
        {
            BusDeadAt = RemovalStoppedAt = SupplyOutAt = LostAt = double.NaN;
            Crew = record.CrewSeats;
            List<VehicleSystemEvent> chain = record.EndCauseChain();
            for (int i = 0; i < chain.Count; i++)
            {
                VehicleSystemEvent e = chain[i];
                switch (e.Kind)
                {
                    case VehicleSystemEventKind.CrewLost:
                        Cause = (CrewLossCause)e.Cause;
                        LostAt = e.Time;
                        break;
                    case VehicleSystemEventKind.BusDead:
                        BusDeadAt = e.Time;
                        BusCause = (PowerShortfall)e.Cause;
                        break;
                    case VehicleSystemEventKind.CarbonDioxideRemovalStopped:
                        RemovalStoppedAt = e.Time;
                        RemovalCause = e.Cause;
                        break;
                }
            }

            // The supply that matters is the cause's own: re-pick it now the cause is known.
            for (int i = 0; i < chain.Count; i++)
            {
                VehicleSystemEventKind kind = chain[i].Kind;
                bool mine = Cause == CrewLossCause.CarbonDioxide ? kind == VehicleSystemEventKind.LithiumHydroxideExhausted
                    : Cause == CrewLossCause.Hypoxia ? kind == VehicleSystemEventKind.OxygenSupplyExhausted
                    : Cause == CrewLossCause.Dehydration && kind == VehicleSystemEventKind.WaterExhausted;
                if (mine)
                {
                    SupplyOutAt = chain[i].Time;
                }
            }
        }
    }
}
