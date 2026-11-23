using Spatium.Core.Bodies;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// A refusal (UX §12 <c>fc.programs[].refusal {kind, values}</c>), an immutable value: the stable <see cref="Kind"/> and
    /// the numbers its sentence needs (meaning per kind, <see cref="ProgramRefusalKind"/>; SI). <see cref="None"/> = available.
    /// </summary>
    public readonly struct ProgramRefusal
    {
        public ProgramRefusal(ProgramRefusalKind kind, double value1, double value2, int index, BodyId body)
        {
            Kind = kind;
            Value1 = value1;
            Value2 = value2;
            Index = index;
            Body = body;
        }

        /// <summary>Available: no refusal.</summary>
        public static ProgramRefusal None => default;

        /// <summary>A refusal with no numbers.</summary>
        public static ProgramRefusal Of(ProgramRefusalKind kind) => new ProgramRefusal(kind, double.NaN, double.NaN, -1, BodyId.None);

        /// <summary>A refusal naming a node or stage.</summary>
        public static ProgramRefusal Of(ProgramRefusalKind kind, int index) => new ProgramRefusal(kind, double.NaN, double.NaN, index, BodyId.None);

        /// <summary>A refusal with two numbers about a body.</summary>
        public static ProgramRefusal Of(ProgramRefusalKind kind, double value1, double value2, BodyId body) =>
            new ProgramRefusal(kind, value1, value2, -1, body);

        /// <summary>A refusal with two numbers about a node or stage.</summary>
        public static ProgramRefusal Of(ProgramRefusalKind kind, double value1, double value2, int index) =>
            new ProgramRefusal(kind, value1, value2, index, BodyId.None);

        public ProgramRefusalKind Kind { get; }

        public double Value1 { get; }

        public double Value2 { get; }

        /// <summary>A node index or stage activation, per kind; −1 when unused.</summary>
        public int Index { get; }

        /// <summary>The body the sentence names, per kind.</summary>
        public BodyId Body { get; }

        /// <summary>True when the program may engage.</summary>
        public bool IsAvailable => Kind == ProgramRefusalKind.None;

        public override string ToString() => IsAvailable ? "available" : $"{Kind} ({Value1:G4}, {Value2:G4}, #{Index}, {Body})";
    }
}
