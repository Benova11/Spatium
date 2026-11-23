using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// A vehicle-system fact leaving Core (<see cref="Simulation.ISimulationEventSink"/>), at its exact time even inside a rails jump.
    /// Meaning of the numbers per <see cref="VehicleSystemEventKind"/>.
    /// </summary>
    public readonly struct VehicleSystemEvent
    {
        public VehicleSystemEvent(double time, VehicleId vehicle, VehicleSystemEventKind kind, double value = 0, int cause = 0, int part = -1,
            BodyId body = default, VehicleSystemEventKind subject = VehicleSystemEventKind.None)
        {
            Time = time;
            Vehicle = vehicle;
            Kind = kind;
            Value = value;
            Cause = cause;
            Part = part;
            Body = body;
            Subject = subject;
        }

        public double Time { get; }
        public VehicleId Vehicle { get; }
        public VehicleSystemEventKind Kind { get; }
        public double Value { get; }
        public int Cause { get; }

        /// <summary>The part instance concerned, or −1.</summary>
        public int Part { get; }

        public BodyId Body { get; }

        /// <summary>For <see cref="VehicleSystemEventKind.ConsequenceAhead"/>: what is ahead.</summary>
        public VehicleSystemEventKind Subject { get; }

        public override string ToString() => $"{Kind} t={Time:F1} v={Value:G4} cause={Cause} part={Part} {Body} {Subject}";
    }
}
