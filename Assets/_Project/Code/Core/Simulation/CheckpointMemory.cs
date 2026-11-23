using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// What <see cref="CheckpointPhase"/> has already taken (S5 T9, review C2): kept in the universe state so a checkpoint carries it and a
    /// restore rewinds it with everything else — a restored touchdown is not taken again, a replayed burn whose node id is re-issued is
    /// checkpointed again, and a second vehicle's launch gets its own Launch checkpoint. Written before the snapshot it describes is taken.
    /// </summary>
    public sealed class CheckpointMemory
    {
        /// <summary>The vehicle whose launch was checkpointed; <see cref="VehicleId.None"/> before any.</summary>
        public VehicleId Launched { get; set; }

        /// <summary>The node id whose before-burn checkpoint was taken; −1 for none.</summary>
        public int BurnNode { get; set; } = -1;

        /// <summary>The active vehicle's situation at the last step.</summary>
        public Situation LastSituation { get; set; }

        /// <summary>The surface ascent's completion was seen at the last step.</summary>
        public bool AscentDone { get; set; }

        /// <summary>ENTRY's PREP was engaged at the last step.</summary>
        public bool Prep { get; set; }

        /// <summary>The body the checkpointed launch left (its reference body on the pad); <see cref="BodyId.None"/> before any (S6 T6b).</summary>
        public BodyId LaunchBody { get; set; }

        /// <summary>The vehicle whose ascent's orbit was checkpointed; <see cref="VehicleId.None"/> before any.</summary>
        public VehicleId OrbitReached { get; set; }

        /// <summary>The node id whose flown burn was checkpointed; −1 for none.</summary>
        public int BurnDoneNode { get; set; } = -1;
    }
}
