using NUnit.Framework;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.AssemblyModel
{
    /// <summary>
    /// The stage an RCS host flies with on the stock LV-9 (UX living-vehicle §8.1: the brief's S2, S3 and R are the stages as built): the second
    /// stage's tanks fly with S4 CORE's engines, the third stage's with S7 TLI's, the service module with S11 RETURN's; the capsule's section has
    /// no engine but a command module.
    /// </summary>
    public sealed class PartStagesTests
    {
        [Test]
        public void The_LV9_RCS_hosts_fly_with_the_brief_stages()
        {
            PartCatalog catalog = TestLv9.Catalog();
            VehicleState lv9 = BlueprintAssembly.Build(TestLv9.Lv9(catalog), catalog);
            var stages = new PartStages(catalog, new VehicleTopology(catalog));

            Assert.That(stages.Of(lv9, TestLv9.FirstS2Tank).EngineActivation, Is.EqualTo(3), "S4 CORE (brief S2)");
            Assert.That(stages.Of(lv9, TestLv9.S3Tank).EngineActivation, Is.EqualTo(6), "S7 TLI (brief S3)");
            Assert.That(stages.Of(lv9, TestLv9.Service3).EngineActivation, Is.EqualTo(10), "S11 RETURN (brief R)");
            Assert.That(stages.Of(lv9, TestLv9.Service3).CommandSection, Is.False);
            PartStage capsule = stages.Of(lv9, TestLv9.Capsule1);
            Assert.That(capsule.EngineActivation, Is.EqualTo(-1));
            Assert.That(capsule.CommandSection, Is.True);
        }
    }
}
