using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Planning;
using Spatium.Core.Recovery;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The entry column's read model (UX return-and-entry §9–§10, §17 <c>entry.*</c>, <c>chutes[]</c>, <c>splash</c>): what the G meter,
    /// HEAT, SHIELD, BOND, the bank indicator, γ and its corridor gauge, RNG, the CHUTES rows and the splashdown report show, graded once
    /// here (<see cref="EntryColumnRules"/>) against Core's limits. SI and radians; NaN means not applicable (the UI shows —). Refreshed
    /// once per frame after the landing model; never formatted here.
    /// </summary>
    /// <summary>The PREP checklist's state (UX §8.1), an immutable value.</summary>
    public readonly struct EntryPrepList
    {
        public EntryPrepList(bool shown, bool oriented, bool jettisoned, bool shieldForward, bool armed, string stage)
        {
            Stage = stage ?? string.Empty;
            Shown = shown;
            Oriented = oriented;
            Jettisoned = jettisoned;
            ShieldForward = shieldForward;
            Armed = armed;
        }

        public bool Shown { get; }
        public bool Oriented { get; }
        public bool Jettisoned { get; }
        public bool ShieldForward { get; }
        public bool Armed { get; }

        /// <summary>The stage the jettison drops, by its label (<c>S11 RETURN</c>, gate S1); empty when none is attached.</summary>
        public string Stage { get; }
    }

    public interface IEntryHudModel
    {
        /// <summary>Which column the cluster's right side shows (one value; the UI's column table reads it).</summary>
        HudColumn Column { get; }

        /// <summary>From the interface to splash nothing recedes (UX return-and-entry §9.1): the HUD stays at full strength.</summary>
        bool HoldsPresence { get; }

        /// <summary>The ENTRY hold chip shows (UX §9.3): a heat shield aboard in the entry regime, or the entry hold held.</summary>
        bool EntryChip { get; }

        /// <summary>
        /// The periapsis is the planned entry (gate S8): the current path's entry fits the corridor on the reference body — the ORBIT block says
        /// <c>37.8 km (entry)</c> in its normal colour instead of a periapsis-in-the-atmosphere caution.
        /// </summary>
        bool PeriapsisIsEntry { get; }

        /// <summary>Under a canopy low in the air (gate S8: below 20 km): the ORBIT block collapses to its header.</summary>
        bool OrbitCollapsed { get; }

        /// <summary>The air has taken hold of the capsule in this entry (0.05 g inside the interface; the skip-out's precondition).</summary>
        bool Captured { get; }

        /// <summary>The body the entry is into (display name).</summary>
        string BodyName { get; }

        /// <summary>Sensed (proper) acceleration now, m/s².</summary>
        double Acceleration { get; }

        /// <summary>Its peak in the air this flight, m/s².</summary>
        double PeakAcceleration { get; }

        /// <summary>The crew's limit, m/s² (+∞: no crew aboard); the G meter's limit tick.</summary>
        double CrewLimit { get; }

        ReadoutLevel AccelerationLevel { get; }

        /// <summary>The crew's record against its limit (the exceedance alert's numbers).</summary>
        CrewLoadReadout Crew { get; }

        /// <summary>Stagnation flux, W/m².</summary>
        double HeatFlux { get; }

        /// <summary>∫ flux dt, J/m² (HEAT's hover line).</summary>
        double HeatLoad { get; }

        /// <summary>The heat shield's flux limit, W/m² (εσT_max⁴); NaN without a shield.</summary>
        double FluxLimit { get; }

        ReadoutLevel HeatLevel { get; }

        bool HasShield { get; }

        /// <summary>Ablator left and at the start, kg.</summary>
        double Ablator { get; }

        double AblatorInitial { get; }

        ReadoutLevel ShieldLevel { get; }

        /// <summary><c>BOND</c>: the hottest part behind the shield and its limit, K (Core's lumped part temperature stands in for the bondline).</summary>
        double BondTemperature { get; }

        double BondLimit { get; }

        ReadoutLevel BondLevel { get; }

        /// <summary>Bank now and commanded, rad (0 lift up, + right); NaN bank without lift.</summary>
        double Bank { get; }

        double BankCommand { get; }

        /// <summary>The ENTRY program's cues (reversal, skip, XR, PRED); "none" until it flies.</summary>
        EntryGuidanceCue Guidance { get; }

        /// <summary>The bank indicator replaces the ADI ball (captured, no drogue out yet).</summary>
        bool BankIndicatorShown { get; }

        /// <summary>The heat shield's angle off the airflow, rad (Core's total angle of attack; trim ≈ 20°).</summary>
        double ShieldAngle { get; }

        /// <summary>The heat shield is off the airflow by more than the §8.2 attitude warning's angle (HudSettings, the one home).</summary>
        bool ShieldOffAirflow { get; }

        /// <summary>Air-relative flight-path angle now, rad.</summary>
        double FlightPathAngle { get; }

        /// <summary>The corridor gauge shows (before capture, an entry predicted on the path).</summary>
        bool CorridorShown { get; }

        /// <summary>The entry the current path makes (kept from before the interface once inside it); <see cref="EntryPrediction.HasEntry"/> false when none.</summary>
        EntryPrediction Prediction { get; }

        /// <summary>The corridor of <see cref="Prediction"/>'s body (<see cref="EntryCorridor.None"/> when none).</summary>
        EntryCorridor Corridor { get; }

        /// <summary><c>RNG</c>: along the surface to the predicted landing point, m; NaN without one.</summary>
        double RangeToGo { get; }

        /// <summary>The time to the entry interface on the current path, s (negative once past it; NaN without an entry).</summary>
        double TimeToInterface { get; }

        /// <summary>The parachute sets in deployment order (the CHUTES rows).</summary>
        IReadOnlyList<ParachuteSetReadout> Chutes { get; }

        /// <summary>The barometric switch.</summary>
        bool ChutesArmed { get; }

        /// <summary>
        /// Under canopy: seconds to the ground below at the open sets' equilibrium descent rate (Core's <c>IParachuteReadouts.TimeToGround</c>,
        /// UX gate S6 re-run C2); NaN with none open, or down.
        /// </summary>
        double CanopyTimeToGround { get; }

        /// <summary>
        /// The PREP checklist (UX §8.1; by hand a passive list in the entry column while EI is under the prep window): shown, and each step's
        /// state — orient (retrograde or the entry hold, or ENTRY flying), jettison, heat shield forward (the entry hold or ENTRY past PREP),
        /// chutes armed. Ticked from state.
        /// </summary>
        EntryPrepList Prep { get; }

        /// <summary>The vehicle carries a stage below its heat shield still (the shield covered; §8.2).</summary>
        bool StageAttached { get; }

        /// <summary>The vehicle is down (splashed or landed) after this flight; <see cref="Splash"/> is its report.</summary>
        bool Down { get; }

        /// <summary>
        /// Down after an entry, from simulation state (not the column latch, which a restore resets): splashed, or landed with a canopy out or the
        /// entry column held.
        /// </summary>
        bool DownAfterEntry { get; }

        /// <summary>The last touchdown's report (null before the first).</summary>
        TouchdownReport Splash { get; }

        /// <summary>Bumped when a new touchdown report arrives.</summary>
        int SplashSerial { get; }
    }
}
