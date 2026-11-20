using System;
using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Vehicles;

namespace Spatium.Tests.EditMode.Gameplay.Session
{
    /// <summary>The session request reaches the pad: the spawn command builds exactly the requested blueprint, placed on the pad.</summary>
    public sealed class SpawnLaunchVehicleCommandTests
    {
        sealed class RecordingFactory : IVehicleFactory
        {
            public VehicleBlueprint Built;

            public VehicleState Create(VehicleBlueprint blueprint, in VehiclePlacement placement)
            {
                Built = blueprint;
                return null;
            }
        }

        sealed class RecordingPad : IPadPlacement
        {
            public VehicleBlueprint Placed;

            public VehiclePlacement OnPad(VehicleBlueprint blueprint, ILaunchSite site, double time)
            {
                Placed = blueprint;
                return default;
            }
        }

        sealed class Request : ISessionRequestSource
        {
            public SessionRequest CurrentSession { get; set; }
        }

        sealed class EmptyUniverse : IUniverseReader
        {
            public double Time => 0;
            public IReadOnlyList<IVehicleReader> Vehicles => Array.Empty<IVehicleReader>();
            public VehicleId ActiveVehicleId => default;

            public bool TryGetActiveVehicle(out IVehicleReader vehicle)
            {
                vehicle = null;
                return false;
            }

            public bool TryGetVehicle(VehicleId id, out IVehicleReader vehicle)
            {
                vehicle = null;
                return false;
            }
        }

        [Test]
        public void The_requested_blueprint_is_the_one_placed_on_the_pad_and_built()
        {
            var designed = new VehicleBlueprint("Edited LV-1", Array.Empty<PartPlacement>(), Array.Empty<BlueprintStage>());
            var request = new Request
            {
                CurrentSession = new SessionRequest(designed, VehicleAscentProgram.Defaults, AssemblyRequest.NewDesign("unused"), string.Empty),
            };
            var factory = new RecordingFactory();
            var pad = new RecordingPad();

            new SpawnLaunchVehicleCommand(factory, pad, null, new EmptyUniverse(), request, new Stock(Lv1)).ExecuteAsync().GetAwaiter().GetResult();

            Assert.That(pad.Placed, Is.SameAs(designed));
            Assert.That(factory.Built, Is.SameAs(designed));
        }

        [Test]
        public void Without_a_request_the_default_stock_vehicle_is_placed()
        {
            var factory = new RecordingFactory();
            var pad = new RecordingPad();

            new SpawnLaunchVehicleCommand(factory, pad, null, new EmptyUniverse(), new Request(), new Stock(Lv1)).ExecuteAsync().GetAwaiter().GetResult();

            Assert.That(factory.Built, Is.SameAs(Lv1.Blueprint));
        }

        static readonly StockVehicle Lv1 = new StockVehicle("lv1", "LV-1",
            new VehicleBlueprint("LV-1", Array.Empty<PartPlacement>(), Array.Empty<BlueprintStage>()), VehicleAscentProgram.Defaults);

        sealed class Stock : IStockVehicles
        {
            public Stock(StockVehicle vehicle) => All = new[] { vehicle };

            public IReadOnlyList<StockVehicle> All { get; }

            public StockVehicle Default => All[0];

            public bool TryGet(string id, out StockVehicle vehicle)
            {
                vehicle = All[0].Id == id ? All[0] : null;
                return vehicle != null;
            }
        }
    }
}
