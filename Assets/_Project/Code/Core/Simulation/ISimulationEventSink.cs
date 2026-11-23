namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Where domain events leave Core (spec §4). The engine side implements it by forwarding each event to its
    /// MessagePipe channel; Core never knows who listens. Events are raised during a step, in step order.
    /// </summary>
    public interface ISimulationEventSink
    {
        void Publish(in VehicleCreated e);
        void Publish(in VehicleDestroyed e);
        void Publish(in StageSeparated e);
        void Publish(in EngineStateChanged e);
        void Publish(in SituationChanged e);
        void Publish(in WarpRateChanged e);
        void Publish(in ReferenceBodyChanged e);
        void Publish(in PartBroken e);
        void Publish(in TouchedDown e);
        void Publish(in TouchdownAssessed e);
        void Publish(in VehicleSystems.VehicleSystemEvent e);
    }
}
