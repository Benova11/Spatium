using System;
using System.Collections.Generic;
using Spatium.Core.Proving;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Sheets
{
    /// <summary>
    /// A sheet built into a vehicle (immutable; S7 T4): the blueprint and the catalogue its parts come from (the catalogue the builder
    /// was given, untouched, plus this design's own parts — the payload's carrier at the sheet's payload and the parts sized for it —
    /// under ids that carry the design's key, <see cref="SheetVehicleBuilder"/>), the mass
    /// statement an estimate reads, and how each structural part was sized. It is the design a proof flies
    /// (<see cref="IProofDesign"/>: another payload is the same vehicle with the payload part's mass replaced, its structure as built).
    /// The hall's editable design is <c>IDesignBlueprintConverter.FromBlueprint</c> of <see cref="Blueprint"/> over <see cref="Parts"/>.
    /// </summary>
    public sealed class SheetVehicle : IProofDesign
    {
        readonly PayloadPartDesign _proof;

        public SheetVehicle(IRocketSheet sheet, PartCatalog parts, VehicleBlueprint blueprint, string payloadPartId, SheetMassStatement mass,
            IReadOnlyList<SheetStructureEntry> structure)
        {
            Sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
            Parts = parts ?? throw new ArgumentNullException(nameof(parts));
            Blueprint = blueprint ?? throw new ArgumentNullException(nameof(blueprint));
            Mass = mass ?? throw new ArgumentNullException(nameof(mass));
            Structure = structure ?? Array.Empty<SheetStructureEntry>();
            _proof = new PayloadPartDesign(sheet.Name, parts, blueprint, payloadPartId);
        }

        public IRocketSheet Sheet { get; }
        public PartCatalog Parts { get; }
        public VehicleBlueprint Blueprint { get; }
        public SheetMassStatement Mass { get; }

        /// <summary>Every part of the stack with its load case and sizing, in the blueprint's order.</summary>
        public IReadOnlyList<SheetStructureEntry> Structure { get; }

        public string Name => _proof.Name;
        public double DesignPayload => _proof.DesignPayload;
        public FlightVehicle At(double payload) => _proof.At(payload);

        /// <summary>The vehicle at the sheet's own payload.</summary>
        public FlightVehicle AsDrawn => new FlightVehicle(Parts, Blueprint);
    }

    /// <summary>
    /// Turns a rocket sheet into a vehicle from the parts catalogue (S7 T4). Pure and deterministic: the same sheet gives the same
    /// design, bit for bit. A sheet the parts cannot build is refused with a plain reason.
    /// </summary>
    public interface ISheetVehicleBuilder
    {
        /// <summary>False with <paramref name="problem"/> ("the 3.7 m thrust structure takes 1, 4, 5, 8 or 9 engines, not 7") when the sheet cannot be built.</summary>
        bool TryBuild(IRocketSheet sheet, out SheetVehicle vehicle, out string problem);
    }
}
