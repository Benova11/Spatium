using System;
using System.Collections.Generic;
using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A vehicle's ground contact as the Contact phase last evaluated it (derived, not saved; buffers reused, allocation-free
    /// once warm): the loaded contact points of the last evaluated step and friction's stick anchors. The touchdown in progress
    /// and its last report are saved state (<see cref="TouchdownState"/>), read through here. A held vehicle keeps the points
    /// it settled on (the support rule reads them). Written only by the Contact phase.
    /// </summary>
    public sealed class GroundContact : IGroundContactReader
    {
        /// <summary>For a save's reader (S6 gate-4 S4): a field the file lacks keeps this default.</summary>
        GroundContact()
        {
        }

        public GroundContact(TouchdownState touchdown)
        {
            _touchdown = touchdown;
        }

        readonly TouchdownState _touchdown;
        ContactPointLoad[] _points = new ContactPointLoad[16];

        // Friction's stick anchors (body-fixed, m) by contact-point key: the last step's, and the ones being written.
        int[] _anchorKeys = new int[16], _nextKeys = new int[16];
        Vector3d[] _anchors = new Vector3d[16], _nextAnchors = new Vector3d[16];
        int _anchorCount, _nextCount;

        /// <summary>The step the points belong to; −1 before any.</summary>
        public long StepIndex { get; private set; } = -1;

        /// <summary>Loaded contact points in the last evaluated step.</summary>
        public int Count { get; private set; }

        public ContactPointLoad this[int index] => index < Count ? _points[index] : throw new ArgumentOutOfRangeException(nameof(index));

        /// <summary>The touchdown in progress and the last report (saved, on <see cref="VehicleState.Touchdown"/>), read through.</summary>
        public bool Touching => _touchdown.Touching;

        /// <summary>The last finished touchdown (null before the first).</summary>
        public TouchdownReport LastReport => _touchdown.LastReport;

        /// <summary>Starts a step's points.</summary>
        public void Begin(long stepIndex)
        {
            StepIndex = stepIndex;
            Count = 0;
        }

        public void Add(in ContactPointLoad point)
        {
            if (Count == _points.Length)
            {
                Array.Resize(ref _points, Count * 2);
            }

            _points[Count++] = point;
        }

        /// <summary>The stick anchor (body-fixed) the point with <paramref name="key"/> had last step, if it was in contact.</summary>
        public bool TryGetAnchor(int key, out Vector3d anchor)
        {
            for (int i = 0; i < _anchorCount; i++)
            {
                if (_anchorKeys[i] == key)
                {
                    anchor = _anchors[i];
                    return true;
                }
            }

            anchor = default;
            return false;
        }

        /// <summary>Records this step's anchor for a point in contact (kept by <see cref="CommitAnchors"/>).</summary>
        public void SetAnchor(int key, Vector3d anchor)
        {
            if (_nextCount == _nextKeys.Length)
            {
                Array.Resize(ref _nextKeys, _nextCount * 2);
                Array.Resize(ref _nextAnchors, _nextCount * 2);
            }

            _nextKeys[_nextCount] = key;
            _nextAnchors[_nextCount++] = anchor;
        }

        /// <summary>This step's anchors replace the last step's (points that left the ground lose theirs).</summary>
        public void CommitAnchors()
        {
            (_anchorKeys, _nextKeys) = (_nextKeys, _anchorKeys);
            (_anchors, _nextAnchors) = (_nextAnchors, _anchors);
            _anchorCount = _nextCount;
            _nextCount = 0;
        }

        /// <summary>Does the part carry ground load in the last evaluated step?</summary>
        public bool Carries(int partInstanceId)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_points[i].PartInstanceId == partInstanceId && _points[i].NormalLoad > 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
