using System.Collections.Generic;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Bodies
{
    /// <summary>
    /// Asks <see cref="ITerrainLoader"/> for a body's terrain as soon as the session can reach it, so it is in long before a
    /// vehicle touches it (brief §E as built): the active vehicle's reference body, its target body, and every body the plan or the
    /// current path visits — a TLI's path reaches the Moon days (in simulation time) before the descent, and the decode takes
    /// about a second off the main thread. Runs after the planning read model, whose predictions it reads; allocation-free (the
    /// loader ignores a body already asked for).
    /// </summary>
    public sealed class TerrainStreamingPresenter : IFramePresenter
    {
        readonly IUniverseReader _universe;
        readonly IPlanningReadModel _planning;
        readonly ITerrainLoader _terrain;

        public TerrainStreamingPresenter(IUniverseReader universe, IPlanningReadModel planning, ITerrainLoader terrain)
        {
            _universe = universe;
            _planning = planning;
            _terrain = terrain;
        }

        public void Present(float frameSeconds)
        {
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return;
            }

            _terrain.Request(vehicle.ReferenceBody);
            if (_planning.Target.Kind == TargetKind.Body)
            {
                _terrain.Request(_planning.Target.Body);
            }

            RequestVisited(_planning.Plan);
            RequestVisited(_planning.Path);
        }

        void RequestVisited(TrajectoryPrediction prediction)
        {
            IReadOnlyList<TrajectoryPatch> patches = prediction.Patches;
            for (int i = 0; i < patches.Count; i++)
            {
                _terrain.Request(patches[i].Body);
            }
        }
    }
}
