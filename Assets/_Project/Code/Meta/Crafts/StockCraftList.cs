using System;
using System.Collections.Generic;

namespace Spatium.Meta.Crafts
{
    /// <summary>An <see cref="IStockCrafts"/> over a fixed list (the engine side fills it from the stock blueprints; <see cref="None"/>: no stock).</summary>
    public sealed class StockCraftList : IStockCrafts
    {
        public static readonly StockCraftList None = new StockCraftList(Array.Empty<CraftDocument>());

        public StockCraftList(IReadOnlyList<CraftDocument> stock)
        {
            Stock = stock ?? Array.Empty<CraftDocument>();
        }

        public IReadOnlyList<CraftDocument> Stock { get; }
    }
}
