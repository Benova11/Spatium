namespace Spatium.Core.Simulation
{
    /// <summary>Everything is always off rails: the fixed-step phases advance every vehicle (loop tests, physics-only runs).</summary>
    public sealed class NullRailsPolicy : IRailsPolicy
    {
        public bool AllOnRails(UniverseState universe) => false;

        public RailsJump NextJump(UniverseState universe, double remaining) => new RailsJump(0, false);

        public void Jump(UniverseState universe, in StepContext context)
        {
        }
    }
}
