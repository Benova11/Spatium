using Spatium.Core.Vehicles;

namespace Spatium.Core.Recovery
{
    /// <summary>One parachute set as the CHUTES row shows it (UX §10.1, §17 <c>chutes[]</c>): an immutable snapshot. SI.</summary>
    public readonly struct ParachuteSetReadout
    {
        public ParachuteSetReadout(string name, int order, ParachuteCanopyState state, int canopies, double load, double fillTimeLeft,
            ParachuteDeployLimits limits, double autoDeployAltitude, ParachuteLimit firstViolation, double timeToInside, ParachuteSetShape shape = default)
        {
            Shape = shape;
            Name = name;
            Order = order;
            State = state;
            Canopies = canopies;
            Load = load;
            FillTimeLeft = fillTimeLeft;
            Limits = limits;
            AutoDeployAltitude = autoDeployAltitude;
            FirstViolation = firstViolation;
            TimeToInside = timeToInside;
        }

        /// <summary>The set's name ("Drogue", "Main").</summary>
        public string Name { get; }

        public int Order { get; }

        public ParachuteCanopyState State { get; }

        public int Canopies { get; }

        /// <summary>Riser load the last step, N.</summary>
        public double Load { get; }

        /// <summary>Seconds until the current inflation stage is full (0 when full or not out).</summary>
        public double FillTimeLeft { get; }

        /// <summary>The deploy limits (q, Mach, altitude band).</summary>
        public ParachuteDeployLimits Limits { get; }

        /// <summary>The barometric rule's altitude, m.</summary>
        public double AutoDeployAltitude { get; }

        /// <summary>The first limit outside now (<see cref="ParachuteLimit.None"/>: safe to deploy).</summary>
        public ParachuteLimit FirstViolation { get; }

        /// <summary>True when the set may be deployed now without tearing and inside its band.</summary>
        public bool InsideEnvelope => FirstViolation == ParachuteLimit.None;

        /// <summary>Seconds until inside the envelope at the present rates (0 inside, +∞ not closing).</summary>
        public double TimeToInside { get; }

        /// <summary>Where the set sits and how big it is now (the canopies' views; the deploy q for the torn alert).</summary>
        public ParachuteSetShape Shape { get; }
    }
}
