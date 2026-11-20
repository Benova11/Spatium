using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// One activation of the design's stage list as the stage editor shows it (UX §6.1, <c>stage[i]</c>). A propulsive
    /// stage (<see cref="IsPropulsive"/>: it ignites engines) carries the figures from the flight's <c>StageStack</c> run on
    /// the design's vehicle under <see cref="Condition"/>; a non-burning stage carries only its items (figures 0, never shown).
    /// <para>Δv is the rocket equation with the lit engines' combined effective exhaust velocity ΣF/Σṁ at the condition's
    /// pressure and their thrust limits; burn time is at the limited throttle to the first propellant's depletion; TWR is
    /// thrust at the condition's pressure over mass × the condition body's surface gravity. The stage's own wet mass is the
    /// vehicle mass at its ignition less that at the next propulsive stage's (the last: all of it); dry likewise.</para>
    /// </summary>
    public sealed class StageReadout
    {
        public StageReadout(int index, IReadOnlyList<StageItem> items, bool isPropulsive, ResolvedCondition condition,
            double deltaV, double deltaVVacuum, double deltaVSeaLevel, double thrust, double twrIgnition, double twrBurnout, double burnTime,
            double massAtIgnition, double massAtBurnout, double stageWetMass, double stageDryMass, IReadOnlyList<ResourceAmount> propellant,
            double pressureAtBurnout)
        {
            Index = index;
            Items = items ?? Array.Empty<StageItem>();
            IsPropulsive = isPropulsive;
            Condition = condition;
            DeltaV = deltaV;
            DeltaVVacuum = deltaVVacuum;
            DeltaVSeaLevel = deltaVSeaLevel;
            Thrust = thrust;
            TwrIgnition = twrIgnition;
            TwrBurnout = twrBurnout;
            BurnTime = burnTime;
            MassAtIgnition = massAtIgnition;
            MassAtBurnout = massAtBurnout;
            StageWetMass = stageWetMass;
            StageDryMass = stageDryMass;
            Propellant = propellant ?? Array.Empty<ResourceAmount>();
            PressureAtBurnout = pressureAtBurnout;
        }

        /// <summary>Activation index (S1 = 0); the UI's number is <c>Index + 1</c>.</summary>
        public int Index { get; }
        public IReadOnlyList<StageItem> Items { get; }
        /// <summary>True when the activation ignites engines (the row shows Δv, TWR, burn time and masses).</summary>
        public bool IsPropulsive { get; }
        public ResolvedCondition Condition { get; }
        /// <summary>
        /// Δv under <see cref="Condition"/>, m/s; under <see cref="StageConditionKind.Ascent"/> the vacuum Δv less the
        /// back-pressure loss along the reference ascent.
        /// </summary>
        public double DeltaV { get; }
        /// <summary>Δv in vacuum, m/s.</summary>
        public double DeltaVVacuum { get; }
        /// <summary>Δv at the launch body's surface pressure, m/s.</summary>
        public double DeltaVSeaLevel { get; }
        /// <summary>Combined thrust of the stage's engines at the condition's pressure (at ignition) and their limits, N.</summary>
        public double Thrust { get; }
        public double TwrIgnition { get; }
        public double TwrBurnout { get; }
        /// <summary>s.</summary>
        public double BurnTime { get; }
        /// <summary>Vehicle mass when the stage lights, kg.</summary>
        public double MassAtIgnition { get; }
        /// <summary>Vehicle mass when it burns out, kg.</summary>
        public double MassAtBurnout { get; }
        /// <summary>The stage's own wet mass (what it carries until the next propulsive stage lights), kg.</summary>
        public double StageWetMass { get; }
        /// <summary>The stage's own dry mass, kg.</summary>
        public double StageDryMass { get; }
        /// <summary>Resources loaded in the stage's own parts, by resource (first-seen order), kg.</summary>
        public IReadOnlyList<ResourceAmount> Propellant { get; }
        /// <summary>
        /// The ambient pressure when the stage burns out, Pa: the condition's, or for <see cref="StageConditionKind.Ascent"/> the
        /// reference ascent's at the burn time (<see cref="TwrBurnout"/> and the burnout load case use it).
        /// </summary>
        public double PressureAtBurnout { get; }
    }
}
