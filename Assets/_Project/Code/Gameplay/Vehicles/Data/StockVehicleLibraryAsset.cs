using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// The stock vehicles the game ships (UX §11: read-only, opened as copies; flown from the entry screen), first is the
    /// default. A new stock vehicle is an entry here, not code (rules §7).
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Vehicles/Stock Vehicle Library", fileName = "StockVehicles")]
    public sealed class StockVehicleLibraryAsset : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Stable id (craft files and the command line name it).")]
            public string id;

            [Tooltip("Shown on the entry screen and the craft list.")]
            public string displayName;

            public VehicleBlueprintAsset blueprint;
        }

        [SerializeField] List<Entry> _vehicles = new List<Entry>();

        public IReadOnlyList<Entry> Vehicles => _vehicles;

#if UNITY_EDITOR
        /// <summary>Editor authoring entry point for the content builders; not available in a player.</summary>
        public void EditorAuthor(List<Entry> vehicles)
        {
            _vehicles = vehicles;
        }
#endif
    }
}
