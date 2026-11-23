using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Space;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Rendering;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The lights the launch cloud is marched for and the water it leaves (S6 T10: grouped so <see cref="LaunchCloudPresenter"/> has one
    /// collaborator for them, rules §1): the Sun's direction, the brightest plume as a point source, and the pad's wetness.
    /// </summary>
    public interface ILaunchCloudLights
    {
        /// <summary>Unit direction to the Sun (scene).</summary>
        Vector3 ToSun { get; }

        /// <summary>The brightest plume near the focus (scene) and whether one is lit.</summary>
        Vector3 PlumePosition { get; }

        bool PlumeLit { get; }

        /// <summary>How wet the pad's surroundings are after the deluge, 0..1 (for the shaders).</summary>
        void SetPadWetness(float wetness);
    }

    /// <inheritdoc cref="ILaunchCloudLights"/>
    public sealed class LaunchCloudLights : ILaunchCloudLights
    {
        readonly IFocusSunlight _sun;
        readonly IPlumeGlow _glow;
        readonly IEffectLighting _effects;

        public LaunchCloudLights(IFocusSunlight sun, IPlumeGlow glow, IEffectLighting effects)
        {
            _sun = sun;
            _glow = glow;
            _effects = effects;
        }

        public Vector3 ToSun => SceneSpace.ToScene(_sun.ToSun);

        public Vector3 PlumePosition => _glow.BrightestPosition;

        public bool PlumeLit => _glow.BrightestCandela > 1f;

        public void SetPadWetness(float wetness) => _effects.SetPadWetness(wetness);
    }
}
