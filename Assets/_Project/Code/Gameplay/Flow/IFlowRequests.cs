using Spatium.Gameplay.Vehicles;

namespace Spatium.Gameplay.Flow
{
    /// <summary>The one home of the standard flow requests (names, copies, the "last edited" rule).</summary>
    public interface IFlowRequests
    {
        /// <summary>The hall with the design last edited this run, else a new design.</summary>
        AssemblyRequest LastOrNewDesign();

        /// <summary>The hall with a new, empty design.</summary>
        AssemblyRequest NewDesign();

        /// <summary>The hall with a copy of a stock vehicle (<c>LV-1 copy</c>, UX §11: stock opens as a copy).</summary>
        AssemblyRequest StockCopy(StockVehicle vehicle);

        /// <summary>A flight of a stock vehicle from the default pad; reverting to assembly opens a copy of it.</summary>
        SessionRequest StockFlight(StockVehicle vehicle);

        /// <summary>The stock flight of <paramref name="vehicle"/> standing targeted at <paramref name="target"/> (the entry screen's mission).</summary>
        SessionRequest MissionFlight(StockVehicle vehicle, Spatium.Core.Bodies.BodyId target);

        /// <summary>A new company: a year on a seed of its own (no two new companies play the same year).</summary>
        CompanyRequest NewCompany();
    }
}
