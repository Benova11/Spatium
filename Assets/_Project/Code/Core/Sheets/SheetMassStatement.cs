using System;
using System.Collections.Generic;

namespace Spatium.Core.Sheets
{
    /// <summary>
    /// One stage's masses and engines as built (immutable, SI): what it weighs empty — everything that leaves with it or, for the last
    /// stage, reaches orbit with it; propellant its engines cannot burn (an unmatched share of the mixture, the attitude thrusters'
    /// own) counts here —, the propellant its engines burn, and the engines' combined figures.
    /// </summary>
    public sealed class SheetStageMass
    {
        public SheetStageMass(double inertMass, double propellant, int engineCount, double vacuumThrust, double vacuumIsp, double seaLevelIsp)
        {
            InertMass = inertMass;
            Propellant = propellant;
            EngineCount = engineCount;
            VacuumThrust = vacuumThrust;
            VacuumIsp = vacuumIsp;
            SeaLevelIsp = seaLevelIsp;
        }

        /// <summary>kg.</summary>
        public double InertMass { get; }

        /// <summary>kg.</summary>
        public double Propellant { get; }

        public int EngineCount { get; }

        /// <summary>All the stage's engines at full throttle in vacuum, N.</summary>
        public double VacuumThrust { get; }

        /// <summary>s.</summary>
        public double VacuumIsp { get; }

        /// <summary>s.</summary>
        public double SeaLevelIsp { get; }

        /// <summary>All the stage's engines at full throttle at sea level, N (the same mass flow at the sea-level specific impulse).</summary>
        public double SeaLevelThrust => VacuumIsp > 0 ? VacuumThrust * SeaLevelIsp / VacuumIsp : 0;
    }

    /// <summary>
    /// A built sheet's mass statement (immutable, SI): the stages bottom-up, the payload and the fairing — all an estimate needs, and the
    /// sums a flight's own figures can be checked against.
    /// </summary>
    public sealed class SheetMassStatement
    {
        public SheetMassStatement(IReadOnlyList<SheetStageMass> stages, double payloadMass, double fairingMass)
        {
            Stages = stages ?? Array.Empty<SheetStageMass>();
            PayloadMass = payloadMass;
            FairingMass = fairingMass;
        }

        /// <summary>Bottom-up: the booster first.</summary>
        public IReadOnlyList<SheetStageMass> Stages { get; }

        /// <summary>kg.</summary>
        public double PayloadMass { get; }

        /// <summary>The fairing, kg (dropped on the way up).</summary>
        public double FairingMass { get; }

        /// <summary>The same vehicle carrying <paramref name="payloadMass"/> kg instead.</summary>
        public SheetMassStatement WithPayload(double payloadMass) => new SheetMassStatement(Stages, payloadMass, FairingMass);

        /// <summary>Stage <paramref name="stage"/> and everything above it but the fairing, as loaded, kg.</summary>
        public double MassFrom(int stage)
        {
            double mass = PayloadMass;
            for (int k = stage; k < Stages.Count; k++)
            {
                mass += Stages[k].InertMass + Stages[k].Propellant;
            }

            return mass;
        }

        /// <summary>On the pad, kg.</summary>
        public double LiftOffMass => MassFrom(0) + FairingMass;
    }
}
