using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Assembly;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Session;
using Spatium.Services.Diagnostics;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Assembly
{
    /// <inheritdoc cref="IAssemblySessionCommands"/>
    /// <remarks>
    /// Moves go through <see cref="IGameFlowService"/> with <see cref="CancellationToken.None"/>: loading the next scene
    /// destroys this scope, and the load must still complete. Disposed with the hall's scope, it records the design as the
    /// last edited one, whichever way the hall was left.
    /// </remarks>
    public sealed class AssemblySessionCommands : IAssemblySessionCommands, IFramePresenter, IDisposable
    {
        readonly IAssemblyInput _input;
        readonly IAssemblyModel _model;
        readonly IGameFlowService _flow;
        readonly IDesignWorkspace _workspace;
        readonly ILogService _log;
        readonly IDesignAnalysis _analysis;
        bool _leaving;

        public AssemblySessionCommands(IAssemblyInput input, IAssemblyModel model, IGameFlowService flow, IDesignWorkspace workspace, ILogService log,
            IDesignAnalysis analysis)
        {
            _input = input;
            _model = model;
            _flow = flow;
            _workspace = workspace;
            _log = log;
            _analysis = analysis;
        }

        public void Present(float frameSeconds)
        {
            if (_input.Read().WasPressed(AssemblyAction.Launch))
            {
                Launch();
            }
        }

        public bool Launch()
        {
            VehicleDesign design = _model.Editor.Design;
            if (_leaving || design.RootInstanceId < 0)
            {
                return false;
            }

            VehicleBlueprint blueprint = _model.Converter.ToBlueprint(design);
            _workspace.Remember(design);
            _leaving = true;
            _log.Info(nameof(AssemblySessionCommands), $"Launching '{design.Name}' ({design.ConnectedPartCount} parts).");
            // A design flies the default program with its kick derived from the lift-off thrust-to-weight the hall shows.
            double liftOffTwr = _analysis.Analyse(design, MissionTargetDefinition.None).Performance.LiftOffTwr;
            // The immutable design value is the "as launched" snapshot: Revert to assembly reopens exactly it.
            Move(_flow.EnterSandboxAsync(new SessionRequest(blueprint, VehicleAscentProgram.Derived(liftOffTwr), AssemblyRequest.Open(design), string.Empty),
                CancellationToken.None)).Forget();
            return true;
        }

        public void ExitToEntry()
        {
            if (_leaving)
            {
                return;
            }

            _leaving = true;
            Move(_flow.EnterEntryAsync(CancellationToken.None)).Forget();
        }

        public void Dispose()
        {
            _workspace.Remember(_model.Editor.Design);
        }

        async UniTaskVoid Move(UniTask move)
        {
            try
            {
                await move;
            }
            catch (Exception exception)
            {
                _leaving = false;
                _log.Exception(nameof(AssemblySessionCommands), exception);
            }
        }
    }
}
