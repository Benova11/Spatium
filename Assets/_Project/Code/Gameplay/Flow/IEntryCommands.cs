using System.Collections.Generic;
using Spatium.Gameplay.Vehicles;

namespace Spatium.Gameplay.Flow
{
    /// <summary>
    /// The entry screen's choices (UX §12): assemble, fly a stock vehicle, quit. "Continue" waits for saves. Bound by the
    /// entry screen's UI and by scripted runs.
    /// </summary>
    public interface IEntryCommands
    {
        /// <summary>The stock vehicles that can be flown, in catalogue order.</summary>
        IReadOnlyList<StockVehicle> StockVehicles { get; }

        /// <summary>Opens the hall with the design last edited this run, or a new one.</summary>
        void Assemble();

        /// <summary>Stands the stock vehicle <paramref name="stockVehicleId"/> on the pad.</summary>
        void FlyStock(string stockVehicleId);

        /// <summary>Quits the game.</summary>
        void Quit();
    }
}
