namespace Spatium.Core.Assembly
{
    /// <summary>Roll-step arithmetic (one home: a turn is 2π / <see cref="AssemblySettings.RollStep"/> steps).</summary>
    public static class RollSteps
    {
        /// <summary>Roll steps in one full turn.</summary>
        public static int PerTurn(AssemblySettings settings) => (int)System.Math.Round(Math.MathD.TwoPi / settings.RollStep);

        /// <summary><paramref name="steps"/> wrapped into 0 .. <see cref="PerTurn"/> − 1.</summary>
        public static int Wrap(int steps, AssemblySettings settings)
        {
            int turn = PerTurn(settings);
            return ((steps % turn) + turn) % turn;
        }
    }
}
