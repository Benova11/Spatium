namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A stage's label, the one home of its form (UX return-and-entry §6.3): the activation number (S = index + 1), then its role —
    /// <c>S9 DESCENT</c>; <c>S9</c> without a role. Read by the HUD and the mission record alike.
    /// </summary>
    public static class StageLabels
    {
        public static string Of(int activation, string role) =>
            string.IsNullOrEmpty(role) ? "S" + (activation + 1) : "S" + (activation + 1) + " " + role;
    }
}
