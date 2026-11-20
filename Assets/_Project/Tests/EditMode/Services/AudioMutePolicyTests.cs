using NUnit.Framework;
using Spatium.Services.Runtime;

namespace Spatium.Tests.EditMode.Services
{
    public sealed class AudioMutePolicyTests
    {
        static readonly string[] Plain = { "Spatium", "-projectPath", "/x" };

        [Test]
        public void BatchMode_Mutes()
        {
            Assert.That(AudioMutePolicy.IsMuted(true, Plain, null), Is.True);
        }

        [Test]
        public void CommandLineFlag_Mutes()
        {
            Assert.That(AudioMutePolicy.IsMuted(false, new[] { "Spatium", "-spatium-mute" }, null), Is.True);
        }

        [TestCase("1", true)]
        [TestCase("true", true)]
        [TestCase("0", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void EnvironmentVariable_MutesOnlyWhenOn(string value, bool expected)
        {
            Assert.That(AudioMutePolicy.IsMuted(false, Plain, value), Is.EqualTo(expected));
        }

        [Test]
        public void NothingSet_IsAudible()
        {
            Assert.That(AudioMutePolicy.IsMuted(false, Plain, null), Is.False);
            Assert.That(AudioMutePolicy.IsMuted(false, null, null), Is.False);
        }
    }
}
