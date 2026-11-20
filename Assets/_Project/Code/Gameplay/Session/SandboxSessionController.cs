using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Diagnostics;
using VContainer.Unity;

namespace Spatium.Gameplay.Session
{
    /// <summary>Starts a sandbox session: runs the startup list, then lets the loop run.</summary>
    public sealed class SandboxSessionController : IAsyncStartable
    {
        readonly ISandboxStartCommand _start;
        readonly ISessionGateControl _gate;
        readonly ILogService _log;

        public SandboxSessionController(ISandboxStartCommand start, ISessionGateControl gate, ILogService log)
        {
            _start = start;
            _gate = gate;
            _log = log;
        }

        public async UniTask StartAsync(CancellationToken cancellation)
        {
            try
            {
                await _start.ExecuteAsync(cancellation);
                _gate.Open();
                _log.Info(nameof(SandboxSessionController), "Sandbox session started.");
            }
            catch (OperationCanceledException)
            {
                // The scene was unloaded while starting. Not a failure.
            }
            catch (Exception exception)
            {
                _log.Exception(nameof(SandboxSessionController), exception);
            }
        }
    }
}
