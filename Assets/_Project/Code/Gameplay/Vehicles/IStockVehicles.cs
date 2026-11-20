using System.Collections.Generic;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>The stock vehicles, mapped to Core blueprints once (rules §9). App-wide, read-only.</summary>
    public interface IStockVehicles
    {
        /// <summary>Every stock vehicle, in catalogue order.</summary>
        IReadOnlyList<StockVehicle> All { get; }

        /// <summary>The default stock vehicle (the first: LV-1).</summary>
        StockVehicle Default { get; }

        /// <summary>The stock vehicle with <paramref name="id"/>, if any.</summary>
        bool TryGet(string id, out StockVehicle vehicle);
    }
}
