using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;

namespace Spatium.Core.Assembly
{
    /// <summary>The reference <see cref="IStageConditionResolver"/> (the rule is stated there).</summary>
    public sealed class StageConditionResolver : IStageConditionResolver
    {
        readonly IBodyCatalog _bodies;
        readonly IAtmosphereModel _atmosphere;
        readonly AssemblySettings _settings;

        public StageConditionResolver(IBodyCatalog bodies, IAtmosphereModel atmosphere, AssemblySettings settings)
        {
            _bodies = bodies;
            _atmosphere = atmosphere;
            _settings = settings;
        }

        public ResolvedCondition ResolveOnPad(StageCondition condition) => Resolve(condition, StageConditionKind.Surface);

        public ResolvedCondition ResolveInFlight(StageCondition condition) => Resolve(condition, StageConditionKind.Vacuum);

        ResolvedCondition Resolve(StageCondition condition, StageConditionKind auto)
        {
            StageConditionKind kind = condition.Kind == StageConditionKind.Auto ? auto : condition.Kind;
            BodyId body = condition.Kind == StageConditionKind.Auto || condition.Body.IsNone ? _settings.LaunchBody : condition.Body;
            CelestialBodyDefinition definition = _bodies.Get(body);
            double gravity = definition.GravitationalParameter / (definition.Radius * definition.Radius);
            double pressure = kind == StageConditionKind.Surface ? _atmosphere.At(body, 0).Pressure : 0;
            return new ResolvedCondition(condition, kind, body, pressure, gravity);
        }
    }
}
