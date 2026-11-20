using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Session;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The <c>descent</c> capture's session start (dev only, installed by <see cref="PlayCapture"/>): the sandbox's own start
    /// order, then — when the session flies the LV-9 lander stack — the stack placed in lunar orbit before the session gate
    /// opens (<see cref="LunarOrbitStart.Place"/>), so no simulation step stands it on the pad.
    /// </summary>
    sealed class LunarOrbitStartCommand : ISandboxStartCommand
    {
        readonly SandboxStartOrder _order;
        readonly ISessionRequestSource _request;
        readonly IObjectResolver _container;

        public LunarOrbitStartCommand(SandboxStartOrder order, ISessionRequestSource request, IObjectResolver container)
        {
            _order = order;
            _request = request;
            _container = container;
        }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            await new SandboxStartCommand(_order).ExecuteAsync(cancellationToken);
            string name = _request.CurrentSession?.Vehicle?.Name;
            if (name != null && name.EndsWith(LunarOrbitStart.LanderStackSuffix))
            {
                LunarOrbitStart.Place(_container);
            }
        }
    }
}
