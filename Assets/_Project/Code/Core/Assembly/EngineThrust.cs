using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>One engine of a stage at a reference condition (<see cref="IReferenceThrust"/>): where it is and how hard it pushes.</summary>
    public readonly struct EngineThrust
    {
        public EngineThrust(int partIndex, int instanceId, Vector3d position, QuaternionD rotation, EngineModuleDefinition engine, double thrust)
        {
            PartIndex = partIndex;
            InstanceId = instanceId;
            Position = position;
            Rotation = rotation;
            Engine = engine;
            Thrust = thrust;
        }

        public int PartIndex { get; }
        public int InstanceId { get; }
        /// <summary>The engine part's origin (where its thrust acts), vehicle frame, m.</summary>
        public Vector3d Position { get; }
        /// <summary>Part → vehicle rotation.</summary>
        public QuaternionD Rotation { get; }
        public EngineModuleDefinition Engine { get; }
        /// <summary>Thrust at the condition's pressure and the engine's limited full throttle, N.</summary>
        public double Thrust { get; }
    }
}
