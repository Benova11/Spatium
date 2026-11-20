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
    /// destroys this scope, and the load must still complete. A move the flow refuses (another is loading) or that fails
    /// leaves the hall usable. Disposed with the hall's scope, it records the design as the last edited one, whichever way
    /// the hall was left.
    /// </remarks>
    public sealed class AssemblySessionCommands : IAssemblySessionCommands, IFramePresenter, IDisposable
    {
        readonly IAssemblyInput _input;
        readonly IAssemblyModel _model;
        readonly ILaunchReadiness _readiness;
        readonly IGameFlowService _flow;
        readonly IDesignWorkspace _workspace;
        readonly ILogService _log;
        readonly IDesignAnalysis _analysis;
        bool _leaving;

        public AssemblySessionCommands(IAssemblyInput input, IAssemblyModel model, ILaunchReadiness readiness, IGameFlowService flow,
            IDesignWorkspace workspace, ILogService log, IDesignAnalysis analysis)
        {
            _input = input;
            _model = model;
            _readiness = readiness;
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

        public LaunchVerdict Launch()
        {
            VehicleDesign design = _model.Editor.Design;
            if (_leaving)
            {
                return new LaunchVerdict(LaunchRefusal.AlreadyLeaving, null);
            }

            LaunchVerdict verdict = _readiness.Check(design);
            if (!verdict.IsAllowed)
            {
                _log.Info(nameof(AssemblySessionCommands), $"Launch refused: {verdict.Refusal}.");
                return verdict;
            }

            VehicleBlueprint blueprint = _model.Converter.ToBlueprint(design);
            _workspace.Remember(design);
            _log.Info(nameof(AssemblySessionCommands), $"Launching '{design.Name}' ({design.ConnectedPartCount} parts).");
            // A design flies the default program with its kick derived from the lift-off thrust-to-weight the hall shows.
            double liftOffTwr = _analysis.Analyse(design, MissionTargetDefinition.None).Performance.LiftOffTwr;
            // The immutable design value is the "as launched" snapshot: Revert to assembly reopens exactly it.
            return Leave(_flow.EnterSandboxAsync(new SessionRequest(blueprint, VehicleAscentProgram.Derived(liftOffTwr), AssemblyRequest.Open(design), string.Empty),
                    CancellationToken.None))
                ? verdict
                : verdict.With(LaunchRefusal.FlowBusy);
        }

        public void ExitToEntry()
        {
            if (!_leaving)
            {
                Leave(_flow.EnterEntryAsync(CancellationToken.None));
            }
        }

        public void Dispose()
        {
            _workspace.Remember(_model.Editor.Design);
        }

        /// <summary>Starts leaving with <paramref name="move"/>; false when the flow refused it at once (nothing changes).</summary>
        bool Leave(UniTask<bool> move)
        {
            if (move.Status == UniTaskStatus.Succeeded && !move.GetAwaiter().GetResult())
            {
                return false;
            }

            _leaving = true;
            Move(move).Forget();
            return true;
        }

        async UniTaskVoid Move(UniTask<bool> move)
        {
            try
            {
                if (!await move)
                {
                    _leaving = false;
                }
            }
            catch (Exception exception)
            {
                _leaving = false;
                _log.Exception(nameof(AssemblySessionCommands), exception);
            }
        }
    }
}
