using System.Collections.Generic;
using Spatium.Gameplay.Vehicles;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// Capture tooling (dev only): the stock vehicles with another one as the default, so a flight scenario that starts on
    /// the pad (<c>StartScreen.Sandbox</c> flies the default) stands that vehicle there — e.g. <c>lv9_*</c> captures.
    /// </summary>
    sealed class StockDefaultOverride : IStockVehicles
    {
        readonly IStockVehicles _stock;
        readonly string _defaultId;

        public StockDefaultOverride(IStockVehicles stock, string defaultId)
        {
            _stock = stock;
            _defaultId = defaultId;
        }

        public IReadOnlyList<StockVehicle> All => _stock.All;

        public StockVehicle Default => _stock.TryGet(_defaultId, out StockVehicle vehicle) ? vehicle : _stock.Default;

        public bool TryGet(string id, out StockVehicle vehicle) => _stock.TryGet(id, out vehicle);
    }
}
