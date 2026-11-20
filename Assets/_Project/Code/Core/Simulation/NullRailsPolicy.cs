namespace Spatium.Core.Simulation
{
    /// <summary>Everything is always off rails: the fixed-step phases advance every vehicle (until the rails task lands).</summary>
    public sealed class NullRailsPolicy : IRailsPolicy
    {
        public bool AllOnRails(UniverseState universe) => false;

        public double NextJump(UniverseState universe, double remaining) => 0;

        public void Jump(UniverseState universe, in StepContext context)
        {
        }
    }
}
