namespace Spatium.Core.Vehicles
{
    /// <summary>A vehicle's <see cref="GroundContact"/>, read-only.</summary>
    public interface IGroundContactReader
    {
        /// <summary>The step the points belong to; −1 before any.</summary>
        long StepIndex { get; }

        /// <summary>Loaded contact points in the last evaluated step.</summary>
        int Count { get; }

        ContactPointLoad this[int index] { get; }

        /// <summary>A touchdown is in progress (first contact made, not yet settled).</summary>
        bool Touching { get; }

        /// <summary>The last finished touchdown (null before the first).</summary>
        TouchdownReport LastReport { get; }
    }
}
