using System;
using Spatium.Gameplay.Session;

namespace Spatium.Tests.EditMode.Gameplay.Support
{
    /// <summary>Test double: a frame presenter that runs a scripted action.</summary>
    public sealed class ScriptedPresenter : IFramePresenter
    {
        readonly Action _present;

        public ScriptedPresenter(Action present)
        {
            _present = present;
        }

        public void Present(float frameSeconds) => _present();
    }
}
