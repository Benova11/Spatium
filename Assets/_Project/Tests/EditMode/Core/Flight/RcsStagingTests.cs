using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// The staging confirm (UX gate B1: a stage holding > 1 % usable propellant asks twice) counts the propellant its engines burn: the M6 RCS
    /// tanks (MMH/NTO) on a spent second stage do not make it "fuelled".
    /// </summary>
    public sealed class RcsStagingTests
    {
        [Test]
        public void A_spent_stage_with_full_rcs_tanks_holds_no_usable_propellant()
        {
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.EarthWithoutAir(parts);
            VehicleState lv9 = sim.Spawn(TestLv9.Lv9(parts), new Vector3d(TestBodies.EarthRadius + 400e3, 0, 0), new Vector3d(0, 7670, 0),
                QuaternionD.Identity, Situation.Coasting);
            foreach (PartState part in lv9.Parts)
            {
                bool secondStage = part.InstanceId >= TestLv9.FirstS2Tank && part.InstanceId < TestLv9.FirstS2Tank + TestLv9.SecondStageTanks;
                foreach (IPartModuleState module in part.Modules)
                {
                    if (secondStage && module is TankModuleState tank)
                    {
                        tank.Amount = 0;
                    }
                }
            }

            lv9.InvalidateMass();
            Assert.That(Rcs(lv9, parts), Is.EqualTo(TestSystems.S2Rcs).Within(1e-9), "the S2 mount's MMH/NTO still loaded");
            var stages = new StageSummary[32];
            int count = sim.Stages.Compute(lv9.Id, stages);
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (stages[i].Activation == 3)
                {
                    found = true;
                    Assert.That(stages[i].PropellantFraction, Is.EqualTo(0), "the second stage's usable (main) propellant: none");
                }
            }

            Assert.That(found, Is.True, "the second stage's ignition is listed");
        }

        static double Rcs(VehicleState vehicle, PartCatalog parts)
        {
            PartState mount = vehicle.Parts[vehicle.IndexOfPart(TestLv9.S2Mount)];
            var modules = parts.Get(mount.DefinitionId).Modules;
            double total = 0;
            for (int m = 0; m < modules.Count; m++)
            {
                total += modules[m] is TankModuleDefinition && mount.Modules[m] is TankModuleState tank ? tank.Amount : 0;
            }

            return total;
        }
    }
}
