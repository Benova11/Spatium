using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The one packing of <see cref="AlertKind.Touchdown"/>'s code (the landing alerts write it, the UI's landing words read it):
    /// <c>TouchdownOutcome</c> × 100 000 + the cause's <see cref="TouchdownLimit"/> flag × 1000 + the 1-based leg × 10 + the leg's
    /// cause (1 bottomed, 2 overloaded, 0 none). Pure.
    /// </summary>
    public static class TouchdownAlertCode
    {
        const int OutcomeScale = 100_000, CauseScale = 1000, LegScale = 10;

        /// <summary>The code for <paramref name="message"/> (the leg is clamped to 0–99).</summary>
        public static int Of(in TouchdownMessage message)
        {
            int legCause = message.LegCause == TouchdownLimit.LegBottomed ? 1 : message.LegCause == TouchdownLimit.LegOverloaded ? 2 : 0;
            int leg = System.Math.Max(0, System.Math.Min(99, message.Leg));
            return (int)message.Outcome * OutcomeScale + (int)message.Cause * CauseScale + leg * LegScale + legCause;
        }

        public static TouchdownOutcome Outcome(int code) => (TouchdownOutcome)(code / OutcomeScale);

        /// <summary>The cause named first (<see cref="TouchdownLimit.None"/> within limits or tipped).</summary>
        public static TouchdownLimit Cause(int code) => (TouchdownLimit)(code % OutcomeScale / CauseScale);

        /// <summary>The 1-based leg the leg cause names; 0 when none.</summary>
        public static int Leg(int code) => code % CauseScale / LegScale;

        /// <summary><see cref="TouchdownLimit.LegBottomed"/>, <see cref="TouchdownLimit.LegOverloaded"/> or <see cref="TouchdownLimit.None"/>.</summary>
        public static TouchdownLimit LegCause(int code)
        {
            int legCause = code % LegScale;
            return legCause == 1 ? TouchdownLimit.LegBottomed : legCause == 2 ? TouchdownLimit.LegOverloaded : TouchdownLimit.None;
        }
    }
}
