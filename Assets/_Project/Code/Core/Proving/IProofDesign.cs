using System;
using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Proving
{
    /// <summary>
    /// A design a proof flies at any payload (the seam a rocket sheet or the hall's design fills): its name, the payload it was drawn for
    /// and the vehicle at another payload mass. Implementations are immutable and safe to call from several threads.
    /// </summary>
    public interface IProofDesign
    {
        string Name { get; }

        /// <summary>The payload the design was drawn for, kg (the proof's first flight, and the "first flight" reserve's payload).</summary>
        double DesignPayload { get; }

        /// <summary>The vehicle carrying <paramref name="payload"/> kg instead (positive).</summary>
        FlightVehicle At(double payload);
    }

    /// <summary>
    /// The reference <see cref="IProofDesign"/>: a blueprint whose payload is one part (a mass simulator, a satellite's bus) of the catalogue;
    /// another payload is the same part with its dry mass replaced — its shape, nodes, aerodynamics and structure as they were.
    /// </summary>
    public sealed class PayloadPartDesign : IProofDesign
    {
        /// <summary>A part's dry mass is positive: payloads under this are flown at this, kg.</summary>
        public const double MinimumPayload = 1.0;

        readonly PartCatalog _parts;
        readonly VehicleBlueprint _blueprint;
        readonly string _payloadPartId;

        public PayloadPartDesign(string name, PartCatalog parts, VehicleBlueprint blueprint, string payloadPartId)
        {
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
            _blueprint = blueprint ?? throw new ArgumentNullException(nameof(blueprint));
            _payloadPartId = payloadPartId;
            Name = name ?? blueprint.Name;
            DesignPayload = parts.Get(payloadPartId).DryMass;
        }

        public string Name { get; }
        public double DesignPayload { get; }

        public FlightVehicle At(double payload)
        {
            double mass = System.Math.Max(MinimumPayload, payload);
            var parts = new List<PartDefinition>(_parts.Parts.Count);
            foreach (PartDefinition p in _parts.Parts)
            {
                parts.Add(p.Id == _payloadPartId
                    ? new PartDefinition(p.Id, p.Name, mass, p.Radius, p.Length, p.CentreOfMassOffset, p.AttachNodes, p.Modules, p.Aero, p.Structure, p.Thermal)
                    : p);
            }

            return new FlightVehicle(new PartCatalog(parts), _blueprint);
        }
    }
}
