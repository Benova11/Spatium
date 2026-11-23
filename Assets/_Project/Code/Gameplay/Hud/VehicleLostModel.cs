using Spatium.Core.Mission;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The vehicle-lost panel's read model (UX return-and-entry §12, gate B8): shown while the active vehicle is lost — the HUD hides and
    /// a centred panel gives the cause, three numbers (γ at the interface from Core's mission record, the peak heat flux and the hottest
    /// bondline against its limit) and the ways on: the newest checkpoint, the launch, the hall. Never formatted here.
    /// </summary>
    public interface IVehicleLostModel
    {
        bool Shown { get; }

        /// <summary>The loss and the flight's peaks it was lost with.</summary>
        IVehicleLossReadout Loss { get; }

        /// <summary>Inertial flight-path angle at the entry interface, rad; NaN when the flight never crossed it.</summary>
        double InterfaceGamma { get; }

        /// <summary>The checkpoint a revert returns to; false when there is none (the button hides).</summary>
        bool TryGetCheckpoint(out Checkpoint checkpoint);
    }

    /// <inheritdoc cref="IVehicleLostModel"/>
    public sealed class VehicleLostModel : IVehicleLostModel
    {
        readonly IFlightHudModel _hud;
        readonly IVehicleLossReadout _loss;
        readonly IMissionRecordReader _mission;
        readonly IRevertCommands _reverts;

        public VehicleLostModel(IFlightHudModel hud, IVehicleLossReadout loss, IMissionRecordReader mission, IRevertCommands reverts)
        {
            _hud = hud;
            _loss = loss;
            _mission = mission;
            _reverts = reverts;
        }

        public bool Shown => _hud.VehicleLost && _loss.Serial > 0;

        public IVehicleLossReadout Loss => _loss;

        public double InterfaceGamma => _mission.Record.TryGetFirst(MissionEventKind.EntryInterface, out MissionEvent ei) ? ei.Value2 : double.NaN;

        public bool TryGetCheckpoint(out Checkpoint checkpoint) => _reverts.TryGetCheckpoint(out checkpoint);
    }
}
