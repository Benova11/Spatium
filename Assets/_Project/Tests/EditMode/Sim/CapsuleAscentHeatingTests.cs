using NUnit.Framework;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The capsule's skin faces (S5 T8, <see cref="PartThermal.FaceHeatCapacity"/>) on the LV-9 ascent (category LongRun): the capsule is the
    /// stack's top part with its apex in the flow, so the face model must not fail it on the way up — the peak apex temperature stays under
    /// the 700 K structure limit with margin (independent figure, gate-4 B3: ~20 kW/m² at 50–70 km would sit near 830 K only at radiative
    /// equilibrium, which the climb never reaches).
    /// </summary>
    [Category("LongRun")]
    public sealed class CapsuleAscentHeatingTests
    {
        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void The_capsule_apex_keeps_its_margin_on_the_LV9_ascent()
        {
            var parts = TestLv9.Catalog();
            var mission = new AscentMission(TestLv9.Lv9(parts), AscentMission.Lv9Parameters, TestSimulation.Earth(parts));
            var observe = mission.Sim.Observer.OnStep;
            double peak = 0, peakAltitude = double.NaN;
            mission.Sim.Observer.OnStep = (universe, context) =>
            {
                observe?.Invoke(universe, context);
                foreach (PartState part in mission.Vehicle.Parts)
                {
                    if (part.DefinitionId == "capsule_2m5" && part.FaceTemperature > peak)
                    {
                        peak = part.FaceTemperature;
                        peakAltitude = mission.Vehicle.Position.Magnitude - TestBodies.EarthRadius;
                    }
                }
            };

            Assert.That(mission.FlyFrames(1500, 1.0 / 60.0, 4), Is.True, "orbit reached");
            TestContext.WriteLine($"capsule apex peak {peak:F0} K at {peakAltitude / 1000:F1} km");
            Assert.That(mission.Vehicle.Situation, Is.Not.EqualTo(Situation.Destroyed));
            Assert.That(peak, Is.LessThan(0.8 * PartThermal.StructureLimit), "the apex face keeps 20 % margin under its limit on the ascent");
        }
    }
}
