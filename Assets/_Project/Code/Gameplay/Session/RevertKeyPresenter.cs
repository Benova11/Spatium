using Spatium.Services.Input;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// F10 (UX spec §5; return UX §12.1): revert to launch through <see cref="IRevertCommands"/> — the launch autosave loaded in place, the
    /// session rebuilt from the pad only when there is none (S6 T5/T6).
    /// </summary>
    public sealed class RevertKeyPresenter : IFramePresenter
    {
        readonly ISessionInput _input;
        readonly IRevertCommands _reverts;

        public RevertKeyPresenter(ISessionInput input, IRevertCommands reverts)
        {
            _input = input;
            _reverts = reverts;
        }

        public void Present(float frameSeconds)
        {
            if (_input.Read().RevertToLaunch)
            {
                _reverts.RevertToLaunch();
            }
        }
    }
}
