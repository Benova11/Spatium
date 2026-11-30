using System.Threading;
using NUnit.Framework;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Support.Sheets;

namespace Spatium.Tests.EditMode.Sim.Proving
{
    /// <summary>
    /// A flight's propulsion lost and its timeline (S8 T6: how a company flight's drawn failure reaches the simulation, and where the
    /// webcast's beats come from), on LV-1 as a sheet on its own program.
    /// </summary>
    public sealed class PropulsionLossTests
    {
        static readonly SheetDesign Lv1 = new SheetDesign { Family = 37, StageCount = 2, S1Tanks = 3, S1Engines = 9, Payload = 15350 };

        static AscentOutcome Fly(PropulsionLossPlan loss)
        {
            FlightVehicle vehicle = TestSheets.BuildStock(Lv1).AsDrawn;
            return new AscentRunner(TestSimulation.EarthFactory()).Fly(
                new AscentFlight(vehicle, TestVehicles.Cape, AscentMission.Lv1Parameters, EngineOutPlan.None, AscentFlight.DefaultTimeLimit, loss), CancellationToken.None);
        }

        /// <summary>The beats in the order a launch has them: off the pad, the thickest air, the booster's separation, the nose cover, cut-off.</summary>
        [Test]
        public void A_flights_timeline_has_its_beats_in_order()
        {
            AscentOutcome flight = Fly(PropulsionLossPlan.None);
            Assert.That(flight.ReachedOrbit, Is.True, flight.Reason);
            AscentTimeline line = flight.Timeline;
            double staging = double.NaN;
            foreach (AscentSeparation separation in line.Separations)
            {
                if (separation.PartInstanceId != SheetVehicleBuilder.FairingInstance && double.IsNaN(staging))
                {
                    staging = separation.Time;
                }
            }

            double noseCover = line.SeparationOf(SheetVehicleBuilder.FairingInstance);
            TestContext.WriteLine($"lift-off {line.LiftOffDelay:F2} s after engaging; max-q T+{line.MaxDynamicPressureTime:F1}, staging T+{staging:F1}, nose cover T+{noseCover:F1}, end T+{line.EndTime:F1}");
            Assert.That(line.LiftOffDelay, Is.GreaterThan(0).And.LessThan(AscentRunner.PadTimeout));
            Assert.That(line.MaxDynamicPressureTime, Is.GreaterThan(0));
            Assert.That(staging, Is.GreaterThan(line.MaxDynamicPressureTime), "the booster goes after the thickest air");
            Assert.That(noseCover, Is.GreaterThan(staging), "the nose cover goes after the second stage lights (the builder's stage list)");
            Assert.That(line.EndTime, Is.GreaterThan(noseCover));
            Assert.That(line.EndTime, Is.EqualTo(flight.FlightTime));
            Assert.That(double.IsNaN(line.PropulsionLostTime), Is.True, "nothing was lost");
        }

        /// <summary>Every engine lost 80 s into the climb: the flight does not reach orbit, and says when it lost them (to the step).</summary>
        [Test]
        public void A_flight_that_loses_its_engines_on_the_way_does_not_reach_orbit()
        {
            AscentOutcome flight = Fly(new PropulsionLossPlan(80.0));
            Assert.That(flight.ReachedOrbit, Is.False, flight.Reason);
            Assert.That(flight.Timeline.PropulsionLostTime, Is.EqualTo(80.0).Within(0.1), flight.Reason);
        }
    }
}
