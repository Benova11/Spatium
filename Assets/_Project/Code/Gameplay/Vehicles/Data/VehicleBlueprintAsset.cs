using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// A pre-assembled vehicle (the craft file's asset form): part placements in the vehicle frame, the stage list and its
    /// payload marker (the last stage a flight program may fire on its own).
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Vehicles/Vehicle Blueprint", fileName = "Vehicle")]
    public sealed class VehicleBlueprintAsset : ScriptableObject
    {
        [Serializable]
        public sealed class Placement
        {
            public int instanceId;
            public PartAsset part;
            public int parentInstanceId = -1;
            public string attachNode;
            public string parentAttachNode;
            [Tooltip("Part origin in the vehicle frame (+Z = nose), metres.")]
            public double x;
            public double y;
            public double z;
            [Tooltip("Rotation of the part about the vehicle +X axis in degrees (180 flips a part end for end).")]
            public double flipDegrees;
            [Tooltip("Rotation of the part about the stack axis in degrees.")]
            public double spinDegrees;
        }

        [Serializable]
        public sealed class Stage
        {
            public List<int> partInstanceIds = new List<int>();
            [Tooltip("The stage's role label on the HUD (BOOST, DESCENT …, UX return-and-entry §6.3); empty for the default from its parts.")]
            public string role;
        }

        [SerializeField] string _vehicleName = "Vehicle";
        [SerializeField] List<Placement> _parts = new List<Placement>();
        [SerializeField] List<Stage> _stages = new List<Stage>();
        [Tooltip("The payload marker: the index of the last stage a flight program may fire on its own (the ascent's last); -1 for all stages.")]
        [SerializeField] int _ascentStageLimit = -1;
        [Tooltip("The vehicle's own ascent program (its kick, limits and hand-over), flown when the ascent program is engaged.")]
        [SerializeField] AscentProgramData _ascentProgram = new AscentProgramData();

#if UNITY_EDITOR
        /// <summary>Editor authoring entry point for the content builders; not available in a player.</summary>
        public void EditorAuthor(string vehicleName, List<Placement> parts, List<Stage> stages, int ascentStageLimit, AscentProgramData ascentProgram)
        {
            _vehicleName = vehicleName;
            _parts = parts;
            _stages = stages;
            _ascentStageLimit = ascentStageLimit;
            _ascentProgram = ascentProgram;
        }
#endif

        public string VehicleName => _vehicleName;
        public IReadOnlyList<Placement> Parts => _parts;
        public IReadOnlyList<Stage> Stages => _stages;

        /// <summary>The payload marker (index into <see cref="Stages"/>); negative for all stages.</summary>
        public int AscentStageLimit => _ascentStageLimit;

        /// <summary>The vehicle's ascent program data (<see cref="AscentProgramData"/>).</summary>
        public AscentProgramData AscentProgram => _ascentProgram;
    }
}
