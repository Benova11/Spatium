using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Bodies;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Bodies
{
    /// <summary>
    /// Session start, after the vehicle exists and before the first step (rules §3; T10 review): the active vehicle's reference
    /// body and its target body (when the target is a body or a site on one) have their terrain loaded, awaited and applied, so the
    /// ground a session starts over never changes under it at a moment set by load speed. Later arrivals are the commit phase's
    /// (<see cref="HeightFieldCommitPhase"/>). Bodies without height data, or none active, cost nothing.
    /// </summary>
    public sealed class AwaitVehicleTerrainCommand : IAsyncCommand
    {
        readonly ITerrainLoader _terrain;
        readonly IUniverseReader _universe;
        readonly IFlightPlanReader _plans;
        readonly IHeightFieldRegistry _registry;

        public AwaitVehicleTerrainCommand(ITerrainLoader terrain, IUniverseReader universe, IFlightPlanReader plans, IHeightFieldRegistry registry)
        {
            _terrain = terrain;
            _universe = universe;
            _plans = plans;
            _registry = registry;
        }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return;
            }

            BodyId reference = vehicle.ReferenceBody;
            PlanTarget target = _plans.TargetOf(vehicle.Id);
            BodyId targetBody = target.Kind == TargetKind.None ? BodyId.None : target.Body;
            await _terrain.LoadAsync(reference, cancellationToken);
            await _terrain.LoadAsync(targetBody, cancellationToken);
            _registry.CommitStaged(reference);
            if (!targetBody.IsNone)
            {
                _registry.CommitStaged(targetBody);
            }
        }
    }
}
