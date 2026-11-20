using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Commands;
using Spatium.Services.Runtime;
using UnityEngine;

namespace Spatium.Services.Audio
{
    /// <summary>
    /// Boot, first step: silences the listener for the whole process when the runtime environment demands it (headless runs,
    /// <c>-spatium-mute</c>, <c>SPATIUM_MUTE</c>) — before any scene, so Boot and every later scene are covered, not only the
    /// scenes that build an audio service. The audio service enforces the same decision afterwards.
    /// </summary>
    public sealed class ApplyEnvironmentMuteCommand : IAsyncCommand
    {
        readonly IRuntimeEnvironment _environment;

        public ApplyEnvironmentMuteCommand(IRuntimeEnvironment environment)
        {
            _environment = environment;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            if (_environment.AudioMuted)
            {
                AudioListener.volume = 0f;
            }

            return UniTask.CompletedTask;
        }
    }
}
