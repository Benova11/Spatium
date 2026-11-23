using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>
    /// Keeps the game's keys the game's (the UX designer's first-session checklist): a clicked <see cref="Button"/> never keeps keyboard
    /// focus, so SPACE (stage) or ENTER cannot press it again; and in flight UI Toolkit's own Tab navigation is switched off — Tab is the
    /// map's focus cycle, and a text field gets focus only by a click. Applied once at each view's bind; buttons built later set
    /// <see cref="NonFocusable"/> themselves.
    /// </summary>
    public static class KeyboardSafety
    {
        /// <summary>Every button under <paramref name="root"/> stops taking focus.</summary>
        public static void ButtonsNonFocusable(VisualElement root) => root.Query<Button>().ForEach(NonFocusable);

        /// <summary>A button that never takes focus.</summary>
        public static void NonFocusable(Button button) => button.focusable = false;

        /// <summary>UI Toolkit's Tab / Shift+Tab focus moves under <paramref name="root"/> are dropped (the game's Tab acts instead).</summary>
        public static void NoTabNavigation(VisualElement root) =>
            root.RegisterCallback<NavigationMoveEvent>(e =>
            {
                if (e.direction == NavigationMoveEvent.Direction.Next || e.direction == NavigationMoveEvent.Direction.Previous)
                {
                    e.StopImmediatePropagation();
                    root.focusController?.IgnoreEvent(e);
                }
            }, TrickleDown.TrickleDown);
    }
}
