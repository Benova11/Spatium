using NUnit.Framework;
using Spatium.Core.Recovery;

namespace Spatium.Tests.EditMode.Core.Recovery
{
    /// <summary>UX return-and-entry §10.1 manual <c>O</c>: inside the envelope it acts; outside the first press asks and the second acts.</summary>
    public sealed class ParachuteDeployRuleTests
    {
        [Test]
        public void Outside_the_envelope_the_first_press_asks_and_the_second_deploys()
        {
            Assert.That(ParachuteDeployRule.Decide(true, false, false), Is.EqualTo(ParachuteDeployDecision.AskAgain));
            Assert.That(ParachuteDeployRule.Decide(true, false, true), Is.EqualTo(ParachuteDeployDecision.Deploy));
            Assert.That(ParachuteDeployRule.Decide(true, true, false), Is.EqualTo(ParachuteDeployDecision.Deploy));
            Assert.That(ParachuteDeployRule.Decide(false, true, true), Is.EqualTo(ParachuteDeployDecision.Nothing));
        }
    }
}
