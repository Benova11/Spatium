using System;
using Spatium.Core.Simulation;

namespace Spatium.Tests.EditMode.Gameplay.Support
{
    /// <summary>Test double: a coordinator whose step runs a scripted action (e.g. raising events into the sink).</summary>
    public sealed class ScriptedCoordinator : ISimulationCoordinator
    {
        readonly Action _step;

        public ScriptedCoordinator(Action step)
        {
            _step = step;
        }

        public double InterpolationAlpha => 0;
        public double RenderTime => 0;
        public int StepsLastFrame => 1;

        public void Advance(double frameSeconds) => _step();
    }
}
