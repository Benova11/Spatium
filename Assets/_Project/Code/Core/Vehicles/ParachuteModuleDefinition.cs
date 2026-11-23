using System;
using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// One set of parachutes — a cluster of identical canopies deployed together (a capsule's drogues, its mains) — as data
    /// (M5 brief §F). Read by <c>Recovery.ParachutePhase</c>:
    /// <list type="bullet">
    /// <item><b>Deploy limits</b> (<see cref="Limits"/>): over the dynamic-pressure or Mach limit at line stretch, or later while
    /// deployed, the canopies tear (opening force scales with q: speed is the wrong tear criterion); the altitude band is where
    /// the set may be deployed (the envelope read-out and the automatic rule), not a tear criterion.</item>
    /// <item><b>Inflation</b>: C_D·S(t) = C_D·S_prev + (C_D·S_stage − C_D·S_prev)·min(1, (t/t_f)²) per reef stage, with
    /// t_f = n·D₀/v at the stage's start (Knacke, <i>Parachute Recovery Systems Design Manual</i>, NWC TP 6575, 1991, (U));
    /// the reefed stage (<see cref="ReefFraction"/> of the full area for <see cref="ReefDuration"/>) then the full canopy.</item>
    /// <item><b>Drag</b> F = −½ρ|v|²·C_D·S(t)·v̂ (v the air-relative velocity of <see cref="AttachPoint"/>) at that point (riser along
    /// the relative wind there; the canopy's own swing and riser elasticity not modelled).</item>
    /// <item><b>Order</b>: sets deploy in ascending <see cref="Order"/>; deploying one cuts the earlier sets still flying (drogues
    /// are cut when the mains go). The automatic rule deploys a set at <see cref="AutoDeployAltitude"/> (barometric, above the
    /// reference radius) once the earlier ones are out, while inside its envelope.</item>
    /// </list>
    /// </summary>
    public sealed class ParachuteModuleDefinition : IPartModuleDefinition
    {
        /// <param name="name">The set's name for read-outs ("Drogue", "Main").</param>
        /// <param name="order">Deployment order (0 first).</param>
        /// <param name="canopies">How many canopies (≥ 1).</param>
        /// <param name="dragAreaPerCanopy">C_D·S of one fully open canopy, m² (in the cluster).</param>
        /// <param name="nominalDiameter">D₀ of one canopy, m (fill time).</param>
        /// <param name="fillConstant">n of the fill time t_f = n·D₀/v.</param>
        /// <param name="reefFraction">The reefed stage's share of the full area, 0..1 (1: no reefing).</param>
        /// <param name="reefDuration">How long the reefed stage lasts from line stretch, s (0: no reefing).</param>
        /// <param name="limits">Deploy limits.</param>
        /// <param name="autoDeployAltitude">The automatic rule's deploy altitude, m above the reference radius.</param>
        /// <param name="attachPoint">Where the risers attach, m, part frame.</param>
        public ParachuteModuleDefinition(string name, int order, int canopies, double dragAreaPerCanopy, double nominalDiameter, double fillConstant,
            double reefFraction, double reefDuration, ParachuteDeployLimits limits, double autoDeployAltitude, Vector3d attachPoint)
        {
            if (canopies < 1 || !(dragAreaPerCanopy > 0) || !(nominalDiameter > 0) || !(fillConstant > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(canopies), "A parachute set has canopies with positive drag area, diameter and fill constant.");
            }

            if (!(reefFraction > 0 && reefFraction <= 1) || !(reefDuration >= 0))
            {
                throw new ArgumentOutOfRangeException(nameof(reefFraction), "Reefing is a fraction in (0, 1] for a non-negative time.");
            }

            Name = name ?? string.Empty;
            Order = order;
            Canopies = canopies;
            DragAreaPerCanopy = dragAreaPerCanopy;
            NominalDiameter = nominalDiameter;
            FillConstant = fillConstant;
            ReefFraction = reefFraction;
            ReefDuration = reefDuration;
            Limits = limits ?? throw new ArgumentNullException(nameof(limits));
            AutoDeployAltitude = autoDeployAltitude;
            AttachPoint = attachPoint;
        }

        /// <summary>The set's name for read-outs.</summary>
        public string Name { get; }

        /// <summary>Deployment order (0 first).</summary>
        public int Order { get; }

        public int Canopies { get; }

        /// <summary>C_D·S of one fully open canopy, m².</summary>
        public double DragAreaPerCanopy { get; }

        /// <summary>D₀ of one canopy, m.</summary>
        public double NominalDiameter { get; }

        /// <summary>n of the fill time t_f = n·D₀/v (Knacke ≈ 8).</summary>
        public double FillConstant { get; }

        /// <summary>The reefed stage's share of the full area (1: unreefed).</summary>
        public double ReefFraction { get; }

        /// <summary>How long the reefed stage lasts from line stretch, s.</summary>
        public double ReefDuration { get; }

        public ParachuteDeployLimits Limits { get; }

        /// <summary>The automatic rule's deploy altitude, m above the reference radius.</summary>
        public double AutoDeployAltitude { get; }

        /// <summary>Where the risers attach, m, part frame.</summary>
        public Vector3d AttachPoint { get; }

        /// <summary>C_D·S of the whole set fully open, m².</summary>
        public double FullDragArea => Canopies * DragAreaPerCanopy;

        /// <summary>True when the set opens reefed first.</summary>
        public bool IsReefed => ReefFraction < 1 && ReefDuration > 0;

        public IPartModuleState CreateState() => new ParachuteModuleState();
    }
}
