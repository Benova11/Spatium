using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Commands;
using Spatium.Services.Rendering;

namespace Spatium.Gameplay.Sky
{
    /// <summary>
    /// Session start, first step: sets up the sky adapter (its profile copy and the static lighting sky, ADR-0021) and gives the Sun its
    /// illuminance — <see cref="SkySettings"/> is its one home — before any frame lights anything or any reflected light reads it.
    /// </summary>
    public sealed class InitializeSkyCommand : IAsyncCommand
    {
        readonly ISkyRendererSetup _setup;
        readonly ISkyRenderer _sky;
        readonly SkySettings _settings;

        public InitializeSkyCommand(ISkyRendererSetup setup, ISkyRenderer sky, SkySettings settings)
        {
            _setup = setup;
            _sky = sky;
            _settings = settings;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            _setup.Initialize();
            _sky.SetSunIlluminance((float)_settings.SunIlluminance);
            return UniTask.CompletedTask;
        }
    }
}
