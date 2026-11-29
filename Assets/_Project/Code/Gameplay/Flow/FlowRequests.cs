using Spatium.Core.Assembly;
using Spatium.Gameplay.Vehicles;

namespace Spatium.Gameplay.Flow
{
    /// <inheritdoc cref="IFlowRequests"/>
    /// <remarks>Names come from <see cref="DesignNames"/>: a new design is <see cref="DesignNames.Untitled"/>; a stock copy is cut to the name limit.</remarks>
    public sealed class FlowRequests : IFlowRequests
    {
        readonly IDesignWorkspace _workspace;

        readonly Spatium.Services.Time.IWallClock _clock;

        public FlowRequests(IDesignWorkspace workspace, Spatium.Services.Time.IWallClock clock)
        {
            _workspace = workspace;
            _clock = clock;
        }

        /// <summary>The seed is the moment the company was founded: wall time names the year once, and is never an input to a rule after.</summary>
        public CompanyRequest NewCompany() => CompanyRequest.New("y1-" + _clock.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));

        public AssemblyRequest LastOrNewDesign() => _workspace.HasLastEdited ? AssemblyRequest.Open(_workspace.LastEdited) : NewDesign();

        public AssemblyRequest NewDesign() => AssemblyRequest.NewDesign(DesignNames.Untitled);

        public AssemblyRequest StockCopy(StockVehicle vehicle) => AssemblyRequest.OpenCopyOf(vehicle.Blueprint, DesignNames.Copy(vehicle.Name, 1));

        public SessionRequest StockFlight(StockVehicle vehicle) => new SessionRequest(vehicle.Blueprint, vehicle.AscentProgram, StockCopy(vehicle), string.Empty);

        public SessionRequest MissionFlight(StockVehicle vehicle, Spatium.Core.Bodies.BodyId target) =>
            new SessionRequest(vehicle.Blueprint, vehicle.AscentProgram, StockCopy(vehicle), string.Empty, target);
    }
}
