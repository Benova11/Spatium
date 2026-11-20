using Spatium.Gameplay.Vehicles;

namespace Spatium.Gameplay.Flow
{
    /// <inheritdoc cref="IFlowRequests"/>
    public sealed class FlowRequests : IFlowRequests
    {
        readonly IDesignWorkspace _workspace;
        readonly GameFlowConfig _config;

        public FlowRequests(IDesignWorkspace workspace, GameFlowConfig config)
        {
            _workspace = workspace;
            _config = config;
        }

        public AssemblyRequest LastOrNewDesign() => _workspace.HasLastEdited ? AssemblyRequest.Open(_workspace.LastEdited) : NewDesign();

        public AssemblyRequest NewDesign() => AssemblyRequest.NewDesign(_config.NewDesignName);

        public AssemblyRequest StockCopy(StockVehicle vehicle) => AssemblyRequest.OpenCopyOf(vehicle.Blueprint, vehicle.Name + _config.CopySuffix);

        public SessionRequest StockFlight(StockVehicle vehicle) => new SessionRequest(vehicle.Blueprint, vehicle.AscentProgram, StockCopy(vehicle), string.Empty);
    }
}
