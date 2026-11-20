using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Planning;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// <see cref="IMapFocus"/>: the cycle Vehicle → Target → nodes in time order → bodies in catalog order (absent items
    /// skipped), kept as a kind and an id so the cycle survives nodes being added, moved or deleted. A node's focus point is the
    /// vehicle on the plan at the node's time, in the node's body frame.
    /// </summary>
    public sealed class MapFocus : IMapFocus
    {
        readonly IUniverseReader _universe;
        readonly ISolarSystem _system;
        readonly IPlanningReadModel _planning;
        readonly ITrajectorySampler _sampler;
        readonly Dictionary<int, string> _nodeNames = new Dictionary<int, string>();

        public MapFocus(IUniverseReader universe, ISolarSystem system, IPlanningReadModel planning, ITrajectorySampler sampler)
        {
            _universe = universe;
            _system = system;
            _planning = planning;
            _sampler = sampler;
        }

        public MapFocusKind Kind { get; private set; }
        public BodyId Body { get; private set; }
        public int NodeId { get; private set; }

        public BodyId FrameBody
        {
            get
            {
                switch (Kind)
                {
                    case MapFocusKind.Target:
                    case MapFocusKind.Body:
                        return Body;
                    case MapFocusKind.Node:
                        return _planning.TryGetNode(NodeId, out PlanningNodeReadout node) && node.HasAnchor ? node.Anchor.Body : VehicleBody();
                    default:
                        return VehicleBody();
                }
            }
        }

        public string Name
        {
            get
            {
                switch (Kind)
                {
                    case MapFocusKind.Target:
                    case MapFocusKind.Body:
                        return _system.Bodies.Get(Body).Name;
                    case MapFocusKind.Node:
                        return NodeName(_planning.TryGetNode(NodeId, out PlanningNodeReadout node) ? node.Index + 1 : 0);
                    default:
                        return _universe.TryGetActiveVehicle(out IVehicleReader vehicle) ? vehicle.Name : string.Empty;
                }
            }
        }

        public Vector3d FocusInRoot(double time)
        {
            switch (Kind)
            {
                case MapFocusKind.Target:
                case MapFocusKind.Body:
                    return _system.PositionInRoot(Body, Vector3d.Zero, time);
                case MapFocusKind.Node:
                    if (_planning.TryGetNode(NodeId, out PlanningNodeReadout node) && node.HasAnchor &&
                        _sampler.TrySampleAt(_planning.Plan, node.Time, node.Anchor.Body, out TrajectoryPoint point))
                    {
                        return _system.PositionInRoot(node.Anchor.Body, point.StateInFrame.Position, time);
                    }

                    return VehicleInRoot(time);
                default:
                    return VehicleInRoot(time);
            }
        }

        public void Refresh()
        {
            bool valid = Kind switch
            {
                MapFocusKind.Target => _planning.Target.Kind == TargetKind.Body && _planning.Target.Body == Body,
                MapFocusKind.Node => _planning.TryGetNode(NodeId, out _),
                MapFocusKind.Body => _system.Bodies.Contains(Body),
                _ => true,
            };

            if (!valid)
            {
                FocusVehicle();
            }
        }

        public void Next() => Step(+1);

        public void Previous() => Step(-1);

        public void FocusVehicle() => Set(MapFocusKind.Vehicle, BodyId.None, 0);

        public void FocusBody(BodyId body) => Set(MapFocusKind.Body, body, 0);

        public void FocusNode(int nodeId) => Set(MapFocusKind.Node, BodyId.None, nodeId);

        void Set(MapFocusKind kind, BodyId body, int nodeId)
        {
            Kind = kind;
            Body = body;
            NodeId = nodeId;
        }

        /// <summary>Steps through the cycle: [vehicle, target?, nodes…, bodies…].</summary>
        void Step(int direction)
        {
            bool hasTarget = _planning.Target.Kind == TargetKind.Body;
            int nodes = _planning.Nodes.Count;
            int bodies = _system.Bodies.Bodies.Count;
            int count = 1 + (hasTarget ? 1 : 0) + nodes + bodies;
            int current = Ordinal(hasTarget);
            int next = ((current + direction) % count + count) % count;

            if (next == 0)
            {
                FocusVehicle();
                return;
            }

            next--;
            if (hasTarget)
            {
                if (next == 0)
                {
                    Set(MapFocusKind.Target, _planning.Target.Body, 0);
                    return;
                }

                next--;
            }

            if (next < nodes)
            {
                FocusNode(_planning.Nodes[next].Id);
                return;
            }

            FocusBody(_system.Bodies.Bodies[next - nodes].Id);
        }

        int Ordinal(bool hasTarget)
        {
            int offset = 1 + (hasTarget ? 1 : 0);
            switch (Kind)
            {
                case MapFocusKind.Target:
                    return hasTarget ? 1 : 0;
                case MapFocusKind.Node:
                    return _planning.TryGetNode(NodeId, out PlanningNodeReadout node) ? offset + node.Index : 0;
                case MapFocusKind.Body:
                    IReadOnlyList<CelestialBodyDefinition> bodies = _system.Bodies.Bodies;
                    for (int i = 0; i < bodies.Count; i++)
                    {
                        if (bodies[i].Id == Body)
                        {
                            return offset + _planning.Nodes.Count + i;
                        }
                    }

                    return 0;
                default:
                    return 0;
            }
        }

        BodyId VehicleBody() => _universe.TryGetActiveVehicle(out IVehicleReader vehicle) ? vehicle.ReferenceBody : _system.Bodies.Root;

        Vector3d VehicleInRoot(double time) =>
            _universe.TryGetActiveVehicle(out IVehicleReader vehicle)
                ? _system.PositionInRoot(vehicle.ReferenceBody, vehicle.Position, time)
                : Vector3d.Zero;

        /// <summary><c>Node 1</c>… built once per number.</summary>
        string NodeName(int number)
        {
            if (!_nodeNames.TryGetValue(number, out string name))
            {
                name = number > 0 ? "Node " + number : "Node";
                _nodeNames[number] = name;
            }

            return name;
        }
    }
}
