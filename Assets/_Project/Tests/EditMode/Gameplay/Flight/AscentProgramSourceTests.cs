using System;
using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles;
using Spatium.Gameplay.Vehicles.Data;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Spatium.Tests.EditMode.Gameplay.Flight
{
    /// <summary>
    /// A vehicle's own ascent program reaches the <see cref="AscentParameters"/> the simulation flies: a stock flight carries
    /// the vehicle asset's program through its session request (its kick, limits and hand-over over the flight-control
    /// defaults, the mission values the defaults'); a design from the hall carries its lift-off thrust-to-weight, from which
    /// the kick is derived (×((T/W − 1)/(T/W_ref − 1))², bounded).
    /// </summary>
    public sealed class AscentProgramSourceTests
    {
        FlightControlSettings _settings;
        GameFlowConfig _config;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<FlightControlSettings>();
            _config = ScriptableObject.CreateInstance<GameFlowConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_settings);
            Object.DestroyImmediate(_config);
        }

        sealed class Request : ISessionRequestSource
        {
            public SessionRequest CurrentSession { get; set; }
        }

        sealed class OneStock : IStockVehicles
        {
            public OneStock(StockVehicle vehicle) => All = new[] { vehicle };

            public System.Collections.Generic.IReadOnlyList<StockVehicle> All { get; }

            public StockVehicle Default => All[0];

            public bool TryGet(string id, out StockVehicle vehicle)
            {
                vehicle = All[0].Id == id ? All[0] : null;
                return vehicle != null;
            }
        }

        static VehicleBlueprint Empty() => new VehicleBlueprint("V", Array.Empty<PartPlacement>(), Array.Empty<BlueprintStage>());

        [Test]
        public void A_stock_vehicle_flies_its_own_program()
        {
            var data = new AscentProgramData
            {
                pitchOverSpeed = 30, pitchKickDegrees = 3.5, maxAccelerationG = 3.5, maxDynamicPressure = 35000, handoverDynamicPressure = 800, handoverAltitude = 90000,
            };
            var stock = new StockVehicle("lv9", "LV-9", Empty(), VehicleDefinitionMapper.ToAscentProgram(data));
            SessionRequest session = new FlowRequests(new DesignWorkspace(), new Spatium.Services.Time.SystemWallClock()).StockFlight(stock);

            AscentParameters program = new AscentProgramSource(_settings, new Request { CurrentSession = session }, new OneStock(stock)).Program;
            AscentParameters defaults = _settings.AscentProgram;
            Assert.That(program.PitchOverSpeed, Is.EqualTo(30));
            Assert.That(program.PitchKick, Is.EqualTo(3.5 * MathD.DegreesToRadians).Within(1e-12));
            Assert.That(program.MaxAcceleration, Is.EqualTo(3.5 * 9.80665).Within(1e-9));
            Assert.That(program.MaxDynamicPressure, Is.EqualTo(35000));
            Assert.That(program.HandoverDynamicPressure, Is.EqualTo(800));
            Assert.That(program.HandoverAltitude, Is.EqualTo(90000));
            Assert.That(program.TargetAltitude, Is.EqualTo(defaults.TargetAltitude), "the mission's values stay the defaults'");
            Assert.That(program.LaunchAzimuth, Is.EqualTo(defaults.LaunchAzimuth));
            Assert.That(program.SteeringErrorLimit, Is.EqualTo(defaults.SteeringErrorLimit));
        }

        [Test]
        public void A_design_flies_the_defaults_with_its_kick_derived_from_its_thrust_to_weight()
        {
            AscentParameters defaults = _settings.AscentProgram;
            double reference = _settings.AscentKickReferenceThrustToWeight;
            AscentParameters Design(double twr) => new AscentProgramSource(_settings, new Request
            {
                CurrentSession = new SessionRequest(Empty(), VehicleAscentProgram.Derived(twr), AssemblyRequest.NewDesign("d"), string.Empty),
            }, new OneStock(new StockVehicle("lv1", "LV-1", Empty(), VehicleAscentProgram.Defaults))).Program;

            Assert.That(Design(reference).PitchKick, Is.EqualTo(defaults.PitchKick).Within(1e-12), "at the reference T/W: the default kick");
            double share = (1.32 - 1) / (reference - 1);
            Assert.That(Design(1.32).PitchKick, Is.EqualTo(defaults.PitchKick * share).Within(1e-12), "LV-9's T/W: the excess share");
            Assert.That(Design(1.05).PitchKick, Is.EqualTo(defaults.PitchKick * AscentKick.MinShare).Within(1e-12), "bounded below");
            Assert.That(Design(2.5).PitchKick, Is.EqualTo(defaults.PitchKick * AscentKick.MaxShare).Within(1e-12), "bounded above");
            Assert.That(Design(1.32).PitchOverSpeed, Is.EqualTo(defaults.PitchOverSpeed), "everything else is the defaults'");
            Assert.That(Design(1.32).MaxDynamicPressure, Is.EqualTo(defaults.MaxDynamicPressure));
        }
    }
}
