using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// A goal without missions (UX §8; immutable data): its legs in flight order. <see cref="None"/> has no legs (no budget
    /// strip, no Δv check). The engine side maps a data asset onto this; <see cref="MissionTargetCatalog"/> holds the
    /// reference values.
    /// </summary>
    public sealed class MissionTargetDefinition
    {
        public MissionTargetDefinition(string id, string name, IReadOnlyList<MissionLegDefinition> legs, bool isEstimate, MissionTimeline timeline = null)
        {
            Timeline = timeline ?? MissionTimeline.None;
            Id = id;
            Name = name;
            Legs = legs ?? Array.Empty<MissionLegDefinition>();
            IsEstimate = isEstimate;
        }

        /// <summary>No target.</summary>
        public static readonly MissionTargetDefinition None = new MissionTargetDefinition("none", "None", Array.Empty<MissionLegDefinition>(), false);

        /// <summary>A custom Δv target: one leg of <paramref name="deltaV"/> m/s (exact, not an estimate).</summary>
        public static MissionTargetDefinition Custom(double deltaV) =>
            new MissionTargetDefinition("custom", "Custom", new[] { new MissionLegDefinition("custom", "Custom", deltaV) }, false);

        /// <summary>Stable id (saved in craft files as the selected target).</summary>
        /// <summary>The target's timeline for the systems' endurance analysis (M6; <see cref="MissionTimeline.None"/>: none).</summary>
        public MissionTimeline Timeline { get; }

        public string Id { get; }
        public string Name { get; }
        public IReadOnlyList<MissionLegDefinition> Legs { get; }
        /// <summary>True when the leg values are estimates including typical losses (the UI says <c>est.</c>).</summary>
        public bool IsEstimate { get; }

        /// <summary>
        /// The sum of the legs' ideal Δv, m/s — without the ascent loss, which depends on the design's lift-off T/W: a design's
        /// requirement is <see cref="DeltaVBudget.Required"/> (the one home of that total).
        /// </summary>
        public double RequiredDeltaV
        {
            get
            {
                double sum = 0;
                for (int i = 0; i < Legs.Count; i++)
                {
                    sum += Legs[i].DeltaV;
                }

                return sum;
            }
        }
    }
}
