using Spatium.Gameplay.Audio;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Audio;
using VContainer;
using VContainer.Unity;

namespace Spatium.App.Installers
{
    /// <summary>
    /// Audio v0: the audio service (the scene's adapter), the flight soundscape's mixing rules, listener environment and its two
    /// presenters. Their place in the frame order is written out in <see cref="SandboxLifetimeScope"/>.
    /// </summary>
    static class AudioInstaller
    {
        public static void Register(IContainerBuilder builder, FlightAudioSettings settings, UnityAudioService audio)
        {
            builder.RegisterInstance(settings);
            builder.RegisterComponent(audio).As<IAudioService, IAudioDiagnostics, IAudioVolumes>();

            builder.Register<FlightMixer>(Lifetime.Scoped).As<IFlightMixer>();
            builder.Register<EngineReadout>(Lifetime.Scoped).As<IEngineReadout>();
            builder.Register<FlightAudioEnvironment>(Lifetime.Scoped).As<IFlightAudioEnvironment>();
            builder.Register<FlightAudioPresenter>(Lifetime.Scoped);
            builder.Register<FlightAudioEvents>(Lifetime.Scoped);
        }
    }
}
