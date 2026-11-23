using System;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The object card's way-home row (UX return-and-entry §7.5): with the parent of the vehicle's moon selected, <c>Plan the return (TEI)</c>;
    /// with the body it is coasting home to selected, <c>Plan a correction (MCC)</c>; with a moon of the parking orbit's body selected, <c>Plan the
    /// free return (TLI)</c> (S5 T8, <see cref="IOutboundPlanningCommands"/>). A click asks Core's planners for the node
    /// (<see cref="IReturnPlanningCommands"/>); the node panel then shows its RESULT and corridor gauge.
    /// </summary>
    public sealed class MapReturnPresenter : IFramePresenter, IDisposable
    {
        readonly MapPlanningView _view;
        readonly IReturnPlanningCommands _commands;
        readonly IOutboundPlanningCommands _outbound;
        readonly IMapInteraction _interaction;
        readonly IViewMode _viewMode;
        ReturnOffer _offer = (ReturnOffer)(-1);
        bool _subscribed;

        public MapReturnPresenter(MapPlanningView view, IReturnPlanningCommands commands, IOutboundPlanningCommands outbound, IMapInteraction interaction, IViewMode viewMode)
        {
            _view = view;
            _commands = commands;
            _outbound = outbound;
            _interaction = interaction;
            _viewMode = viewMode;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (!_subscribed)
            {
                _subscribed = true;
                _view.ButtonClicked += OnButton;
            }

            ReturnOffer offer = !_viewMode.MapOpen || !_interaction.HasSelectedBody ? ReturnOffer.None
                : _outbound.OffersFreeReturn(_interaction.SelectedBody) ? ReturnOffer.FreeReturn : _commands.Offer(_interaction.SelectedBody);
            if (offer == _offer)
            {
                return;
            }

            _offer = offer;
            _view.SetRegionClass(MapPlanningRegion.ObjectReturnRow, "object-site-row--none", offer == ReturnOffer.None);
            _view.SetText(MapPlanningText.ObjectReturn, offer == ReturnOffer.Correction ? "Plan a correction (MCC)"
                : offer == ReturnOffer.FreeReturn ? "Plan the free return (TLI)" : "Plan the return (TEI)");
        }

        public void Dispose()
        {
            if (_subscribed)
            {
                _view.ButtonClicked -= OnButton;
            }
        }

        void OnButton(MapPlanningButton button)
        {
            if (button != MapPlanningButton.ObjectReturn)
            {
                return;
            }

            if (_offer == ReturnOffer.TransEarth)
            {
                _commands.PlanReturn();
            }
            else if (_offer == ReturnOffer.Correction)
            {
                _commands.PlanCorrection();
            }
            else if (_offer == ReturnOffer.FreeReturn)
            {
                _outbound.PlanFreeReturn(_interaction.SelectedBody);
            }
        }
    }
}
