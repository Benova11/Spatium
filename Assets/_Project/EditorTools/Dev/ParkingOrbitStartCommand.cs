using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Session;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The planning captures' session start (dev only, installed by <see cref="PlayCapture"/> for <c>plan_*</c> scenarios): the
    /// sandbox's own start order, then — when the session flies the LV-9 upper stack — the vehicle moved from the pad into the
    /// parking orbit before the session gate opens, so no simulation step ever stands the stack on its engine bell.
    /// </summary>
    sealed class ParkingOrbitStartCommand : ISandboxStartCommand
    {
        readonly SandboxStartOrder _order;
        readonly ISessionRequestSource _request;
        readonly IObjectResolver _container;

        public ParkingOrbitStartCommand(SandboxStartOrder order, ISessionRequestSource request, IObjectResolver container)
        {
            _order = order;
            _request = request;
            _container = container;
        }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            await new SandboxStartCommand(_order).ExecuteAsync(cancellationToken);
            string name = _request.CurrentSession?.Vehicle?.Name;
            if (name != null && name.EndsWith(ParkingOrbitStart.UpperStackSuffix))
            {
                ParkingOrbitStart.PlaceInOrbit(_container, ParkingOrbitStart.ParkingAltitude, ParkingOrbitStart.FreeReturnLead, ParkingOrbitStart.NodeAfter);
            }
        }
    }
}
