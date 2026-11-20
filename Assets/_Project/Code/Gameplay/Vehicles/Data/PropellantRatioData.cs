using System;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>One propellant an engine burns and its share of the mass flow (authoring form).</summary>
    [Serializable]
    public sealed class PropellantRatioData
    {
        public string resource;
        public double massFraction;
    }
}
