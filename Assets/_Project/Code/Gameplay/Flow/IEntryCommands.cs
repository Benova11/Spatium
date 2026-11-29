using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Vehicles;

namespace Spatium.Gameplay.Flow
{
    /// <summary>
    /// The entry screen's choices (UX §12, the UX gate's first 30 seconds; living-vehicle UX §11.3): the mission (fly to the Moon and back),
    /// CONTINUE and LOAD… (a session from a save), assemble, free flight of a stock vehicle, quit. Bound by the entry screen's UI and by
    /// scripted runs.
    /// </summary>
    public interface IEntryCommands
    {
        /// <summary>
        /// Starts a session from the save <paramref name="slotId"/>: the sandbox loads it before its first frame (paused). True once the sandbox
        /// was entered; false when it was not — no slot, another scene change under way (the flow's guard), or the scene failed to load.
        /// </summary>
        UniTask<bool> ResumeAsync(string slotId);

        /// <summary>The stock vehicles that can be flown, in catalogue order.</summary>
        IReadOnlyList<StockVehicle> StockVehicles { get; }

        /// <summary>The mission's vehicle (the entry screen's primary action); false when the configured one is missing.</summary>
        bool TryGetMissionVehicle(out StockVehicle vehicle);

        /// <summary>Stands the mission's vehicle on the pad targeted at the mission's body (the Moon).</summary>
        void FlyMission();

        /// <summary>Opens the hall with the design last edited this run, or a new one.</summary>
        void Assemble();

        /// <summary>Stands the stock vehicle <paramref name="stockVehicleId"/> on the pad.</summary>
        void FlyStock(string stockVehicleId);

        /// <summary>Founds a new company: the company scene opens on its Board (UX year-one §10).</summary>
        void NewCompany();

        /// <summary>Takes up the company save <paramref name="slotId"/> on its Board.</summary>
        void ContinueCompany(string slotId);

        /// <summary>Quits the game.</summary>
        void Quit();
    }
}
