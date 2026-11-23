namespace Spatium.Core.Simulation
{
    /// <summary>Drops every event (headless runs, tests that do not listen).</summary>
    public sealed class NullSimulationEventSink : ISimulationEventSink
    {
        public void Publish(in VehicleCreated e) { }
        public void Publish(in VehicleDestroyed e) { }
        public void Publish(in StageSeparated e) { }
        public void Publish(in EngineStateChanged e) { }
        public void Publish(in SituationChanged e) { }
        public void Publish(in WarpRateChanged e) { }
        public void Publish(in ReferenceBodyChanged e) { }
        public void Publish(in PartBroken e) { }
        public void Publish(in TouchedDown e) { }
        public void Publish(in TouchdownAssessed e) { }
        public void Publish(in VehicleSystems.VehicleSystemEvent e) { }
    }
}
