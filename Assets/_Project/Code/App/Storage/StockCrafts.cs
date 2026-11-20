using System;
using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Vehicles;
using Spatium.Meta.Crafts;

namespace Spatium.App.Storage
{
    /// <summary>
    /// Meta's <see cref="IStockCrafts"/>: the stock vehicles (<see cref="IStockVehicles"/>, from their blueprint assets) as
    /// read-only craft documents — each blueprint converted to a design by Core, its card figures from Core's analysis, its
    /// craft id the stock id. Built on first use. Lives with the composition root because Gameplay's stock vehicles and Meta's
    /// documents meet only here.
    /// </summary>
    public sealed class StockCrafts : IStockCrafts
    {
        /// <summary>Stock files carry a fixed date: they are not edited by the player.</summary>
        static readonly DateTime StockDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        readonly IStockVehicles _stock;
        readonly IDesignBlueprintConverter _converter;
        readonly IDesignAnalysis _analysis;
        List<CraftDocument> _documents;

        public StockCrafts(IStockVehicles stock, IDesignBlueprintConverter converter, IDesignAnalysis analysis)
        {
            _stock = stock;
            _converter = converter;
            _analysis = analysis;
        }

        public IReadOnlyList<CraftDocument> Stock
        {
            get
            {
                if (_documents == null)
                {
                    _documents = new List<CraftDocument>(_stock.All.Count);
                    for (int i = 0; i < _stock.All.Count; i++)
                    {
                        _documents.Add(Document(_stock.All[i]));
                    }
                }

                return _documents;
            }
        }

        CraftDocument Document(StockVehicle vehicle)
        {
            VehicleDesign converted = _converter.FromBlueprint(vehicle.Blueprint);
            var design = new VehicleDesign(vehicle.Name, converted.Parts, converted.RootInstanceId, converted.Stages, converted.AutoStaging,
                converted.NextInstanceId, converted.NextSymmetryGroup);
            DesignReadout readout = _analysis.Analyse(design, MissionTargetDefinition.None);
            var summary = new CraftSummary(readout.PartCount, readout.Geometry.Height, readout.Performance.MassWet, readout.Performance.DeltaVVacuum);
            return new CraftDocument(vehicle.Id, string.Empty, StockDate, StockDate, string.Empty, MissionTargetDefinition.None.Id, summary, design);
        }
    }
}
