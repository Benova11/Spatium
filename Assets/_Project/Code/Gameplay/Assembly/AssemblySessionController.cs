using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Session;
using Spatium.Services.Diagnostics;
using VContainer.Unity;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>Opens the hall: runs the startup list, then lets the hall's loop run.</summary>
    public sealed class AssemblySessionController : IAsyncStartable
    {
        readonly IAssemblyStartCommand _start;
        readonly ISessionGateControl _gate;
        readonly ILogService _log;

        public AssemblySessionController(IAssemblyStartCommand start, ISessionGateControl gate, ILogService log)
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
                _log.Info(nameof(AssemblySessionController), "Assembly hall open.");
            }
            catch (OperationCanceledException)
            {
                // The scene was unloaded while opening. Not a failure.
            }
            catch (Exception exception)
            {
                _log.Exception(nameof(AssemblySessionController), exception);
            }
        }
    }
}
