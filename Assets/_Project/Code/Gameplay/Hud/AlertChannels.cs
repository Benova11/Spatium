using MessagePipe;
using Spatium.Core.Simulation;

namespace Spatium.Gameplay.Hud
{
    /// <summary>The simulation channels the alert feed listens to, as one dependency (rules §5).</summary>
    public sealed class AlertChannels
    {
        public AlertChannels(ISubscriber<EngineStateChanged> engines, ISubscriber<StageSeparated> separations,
            ISubscriber<VehicleDestroyed> destroyed, ISubscriber<ReferenceBodyChanged> referenceChanges, ISubscriber<WarpRateChanged> warp,
            ISubscriber<PartBroken> broken)
        {
            Engines = engines;
            Separations = separations;
            Destroyed = destroyed;
            ReferenceChanges = referenceChanges;
            Warp = warp;
            Broken = broken;
        }

        public ISubscriber<EngineStateChanged> Engines { get; }
        public ISubscriber<StageSeparated> Separations { get; }
        public ISubscriber<VehicleDestroyed> Destroyed { get; }
        public ISubscriber<ReferenceBodyChanged> ReferenceChanges { get; }
        public ISubscriber<WarpRateChanged> Warp { get; }

        /// <summary>A connection broke under load (the structural model's event).</summary>
        public ISubscriber<PartBroken> Broken { get; }
    }
}
