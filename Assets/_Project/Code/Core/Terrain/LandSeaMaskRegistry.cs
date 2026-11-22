using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;

namespace Spatium.Core.Terrain
{
    /// <summary>The reference <see cref="ILandSeaMaskSource"/>/<see cref="ILandSeaMaskRegistry"/>: one mask per body, looked up (never iterated).</summary>
    public sealed class LandSeaMaskRegistry : ILandSeaMaskSource, ILandSeaMaskRegistry
    {
        readonly Dictionary<BodyId, LandSeaMask> _masks = new Dictionary<BodyId, LandSeaMask>();

        public void Register(BodyId body, LandSeaMask mask) => _masks[body] = mask ?? throw new ArgumentNullException(nameof(mask));

        public bool TryGet(BodyId body, out LandSeaMask mask) => _masks.TryGetValue(body, out mask);
    }
}
