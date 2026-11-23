using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Bodies;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Flow;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// Session start, after the vehicle stands on the pad: a mission flight (<see cref="SessionRequest.Target"/>, the entry screen's
    /// <c>FLY TO THE MOON AND BACK</c>) starts targeted at its body — the pad's WINDOW row reads the target (UX return-and-entry §5.3).
    /// Through Core's <see cref="ITargetEditor"/>, the one writer of a vehicle's target; before the terrain wait, so the target body's
    /// ground loads with the rest.
    /// </summary>
    public sealed class SetMissionTargetCommand : IAsyncCommand
    {
        readonly ISessionRequestSource _request;
        readonly IUniverseReader _universe;
        readonly ITargetEditor _targets;

        public SetMissionTargetCommand(ISessionRequestSource request, IUniverseReader universe, ITargetEditor targets)
        {
            _request = request;
            _universe = universe;
            _targets = targets;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            BodyId target = _request.CurrentSession?.Target ?? BodyId.None;
            if (!target.Equals(BodyId.None))
            {
                _targets.SetTarget(_universe.ActiveVehicleId, PlanTarget.ForBody(target));
            }

            return UniTask.CompletedTask;
        }
    }
}
