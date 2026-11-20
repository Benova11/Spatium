using System.Collections.Generic;
using Spatium.Gameplay.Session;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// Shows what is on the cursor (UX §4.1): one ghost view per held part from the factory's pools, rebuilt only when the
    /// held content changes, posed every frame from the interaction's ghost pose, in the caution look while an incompatible
    /// node is in reach. With symmetry above ×1 only the picked position is drawn (the copies appear on placement).
    /// </summary>
    public sealed class GhostPresenter : IFramePresenter
    {
        readonly IAssemblyInteraction _interaction;
        readonly IAssemblyViewFactory _factory;
        readonly List<GhostPartView> _views = new List<GhostPartView>();
        int _revision = -1;
        string _heldPartId;
        int _heldInstance = -1;
        int _heldCount = -1;

        public GhostPresenter(IAssemblyInteraction interaction, IAssemblyViewFactory factory)
        {
            _interaction = interaction;
            _factory = factory;
        }

        public void Present(float frameSeconds)
        {
            if (_interaction.Revision != _revision)
            {
                _revision = _interaction.Revision;
                Rebuild();
            }

            if (_views.Count == 0)
            {
                return;
            }

            Vector3 position = _interaction.GhostPosition;
            Quaternion rotation = _interaction.GhostRotation;
            IReadOnlyList<HeldPart> held = _interaction.HeldParts;
            for (int i = 0; i < _views.Count && i < held.Count; i++)
            {
                _views[i].SetPose(position + rotation * held[i].LocalPosition, rotation * held[i].LocalRotation);
            }
        }

        void Rebuild()
        {
            IReadOnlyList<HeldPart> held = _interaction.HeldParts;
            if (_interaction.HeldPartId != _heldPartId || _interaction.HeldInstanceId != _heldInstance || held.Count != _heldCount)
            {
                _heldPartId = _interaction.HeldPartId;
                _heldInstance = _interaction.HeldInstanceId;
                _heldCount = held.Count;
                for (int i = 0; i < _views.Count; i++)
                {
                    _factory.ReleaseGhost(_views[i]);
                }

                _views.Clear();
                for (int i = 0; i < held.Count; i++)
                {
                    _views.Add(_factory.AcquireGhost(held[i].PartId));
                }
            }

            bool incompatible = !_interaction.IsSnapped && _interaction.TargetNode >= 0;
            for (int i = 0; i < _views.Count; i++)
            {
                _views[i].SetIncompatible(incompatible);
            }
        }
    }
}
