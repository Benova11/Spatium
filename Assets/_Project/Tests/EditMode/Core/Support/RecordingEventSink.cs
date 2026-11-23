using System.Collections.Generic;
using Spatium.Core.Simulation;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>Test double: records every event in order.</summary>
    public sealed class RecordingEventSink : ISimulationEventSink
    {
        public List<object> All { get; } = new List<object>();
        public List<StageSeparated> Separations { get; } = new List<StageSeparated>();
        public List<EngineStateChanged> Engines { get; } = new List<EngineStateChanged>();
        public List<SituationChanged> Situations { get; } = new List<SituationChanged>();
        public List<VehicleCreated> Created { get; } = new List<VehicleCreated>();
        public List<WarpRateChanged> Warps { get; } = new List<WarpRateChanged>();
        public List<VehicleDestroyed> Destroyed { get; } = new List<VehicleDestroyed>();
        public List<ReferenceBodyChanged> ReferenceChanges { get; } = new List<ReferenceBodyChanged>();
        public List<TouchedDown> Touchdowns { get; } = new List<TouchedDown>();
        public List<PartBroken> Broken { get; } = new List<PartBroken>();
        public List<TouchdownAssessed> Assessed { get; } = new List<TouchdownAssessed>();
        public List<Spatium.Core.VehicleSystems.VehicleSystemEvent> Systems { get; } = new List<Spatium.Core.VehicleSystems.VehicleSystemEvent>();

        public void Publish(in VehicleCreated e) { Created.Add(e); All.Add(e); }
        public void Publish(in VehicleDestroyed e) { Destroyed.Add(e); All.Add(e); }
        public void Publish(in StageSeparated e) { Separations.Add(e); All.Add(e); }
        public void Publish(in EngineStateChanged e) { Engines.Add(e); All.Add(e); }
        public void Publish(in SituationChanged e) { Situations.Add(e); All.Add(e); }
        public void Publish(in WarpRateChanged e) { Warps.Add(e); All.Add(e); }
        public void Publish(in ReferenceBodyChanged e) { ReferenceChanges.Add(e); All.Add(e); }
        public void Publish(in PartBroken e) { Broken.Add(e); All.Add(e); }
        public void Publish(in TouchedDown e) { Touchdowns.Add(e); All.Add(e); }
        public void Publish(in TouchdownAssessed e) { Assessed.Add(e); All.Add(e); }
        public void Publish(in Spatium.Core.VehicleSystems.VehicleSystemEvent e) { Systems.Add(e); }
    }
}
