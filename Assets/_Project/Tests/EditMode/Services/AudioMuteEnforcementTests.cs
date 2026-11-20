using NUnit.Framework;
using Spatium.Services.Audio;
using Spatium.Services.Runtime;
using UnityEngine;
using VContainer;

namespace Spatium.Tests.EditMode.Services
{
    /// <summary>
    /// A run the environment mutes (headless, <c>-spatium-mute</c>, <c>SPATIUM_MUTE</c>) must stay silent whatever the game asks:
    /// the player's unmute never overrides it (a real bug: a public <c>SetMasterMuted(false)</c> used to unmute a headless run).
    /// </summary>
    public sealed class AudioMuteEnforcementTests
    {
        sealed class MutedEnvironment : IRuntimeEnvironment
        {
            public bool IsAutomatedTestSession => true;
            public bool AudioMuted => true;
        }

        GameObject _host;
        float _volumeBefore;

        [SetUp]
        public void SetUp()
        {
            _volumeBefore = AudioListener.volume;
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null)
            {
                Object.DestroyImmediate(_host);
            }

            AudioListener.volume = _volumeBefore;
        }

        [Test]
        public void With_a_muted_environment_the_listener_stays_silent_after_an_unmute()
        {
            // Start audible, so a silent result is the service's doing (nothing plays: no voice is started).
            AudioListener.volume = 1f;
            _host = new GameObject("Audio under test");
            var audio = _host.AddComponent<UnityAudioService>();
            var builder = new ContainerBuilder();
            builder.RegisterInstance<IRuntimeEnvironment>(new MutedEnvironment());
            using (IObjectResolver container = builder.Build())
            {
                container.Inject(audio);
            }

            audio.SetMasterMuted(true);
            audio.SetMasterMuted(false);

            Assert.That(AudioListener.volume, Is.EqualTo(0f));
            Assert.That(audio.Muted, Is.True);
        }
    }
}
