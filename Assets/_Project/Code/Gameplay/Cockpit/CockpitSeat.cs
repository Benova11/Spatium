using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Vehicles;
using UnityEngine;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>
    /// Finds the commander's seat each frame, after the vehicles are posed and before the camera (rules §11.4: the eye's scene pose comes
    /// from the drawn part, which the floating origin placed): the active vehicle's first part with an interior, and its part view.
    /// </summary>
    public sealed class CockpitSeat : IFramePresenter, ICockpitSeat
    {
        readonly IUniverseReader _universe;
        readonly IVehicleViewReader _views;
        readonly ICockpitInteriorLibrary _interiors;

        public CockpitSeat(IUniverseReader universe, IVehicleViewReader views, ICockpitInteriorLibrary interiors)
        {
            _universe = universe;
            _views = views;
            _interiors = interiors;
        }

        public bool Available { get; private set; }

        public VehicleId Vehicle { get; private set; }

        public string PartId { get; private set; } = string.Empty;

        public PartView Part { get; private set; }

        public CockpitInteriorView Interior { get; private set; }

        public bool TryGetEye(out Vector3 position, out Quaternion rotation)
        {
            if (!Available)
            {
                position = Vector3.zero;
                rotation = Quaternion.identity;
                return false;
            }

            Transform anchor = Part.Visual;
            position = anchor.TransformPoint(Interior.EyePosition);
            rotation = anchor.rotation * Interior.EyeRotation;
            return true;
        }

        public void Present(float frameSeconds)
        {
            Available = false;
            Part = null;
            Interior = null;
            PartId = string.Empty;
            Vehicle = default;
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle) || vehicle.Situation == Situation.Destroyed)
            {
                return;
            }

            IReadOnlyList<IPartReader> parts = vehicle.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                IPartReader part = parts[i];
                if (_interiors.TryGet(part.DefinitionId, out CockpitInteriorView interior)
                    && _views.TryGetPart(vehicle.Id.Value, part.InstanceId, out PartView view) && view.Visual != null)
                {
                    Available = true;
                    Part = view;
                    Interior = interior;
                    PartId = part.DefinitionId;
                    Vehicle = vehicle.Id;
                    return;
                }
            }
        }
    }
}
