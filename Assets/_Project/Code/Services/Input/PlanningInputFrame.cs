namespace Spatium.Services.Input
{
    /// <summary>The map's planning intents for one frame (planning UX §9), as plain values.</summary>
    public readonly struct PlanningInputFrame
    {
        public PlanningInputFrame(bool addNode, bool target, bool deleteNode, int nudgePressed, int nudgeHeld, bool earlier, bool later,
            bool orbitEarlier, bool orbitLater, bool warpToEvent, bool grid, bool frame, bool coarse, bool fine)
        {
            AddNode = addNode;
            Target = target;
            DeleteNode = deleteNode;
            NudgePressed = nudgePressed;
            NudgeHeld = nudgeHeld;
            Earlier = earlier;
            Later = later;
            OrbitEarlier = orbitEarlier;
            OrbitLater = orbitLater;
            WarpToEvent = warpToEvent;
            Grid = grid;
            Frame = frame;
            Coarse = coarse;
            Fine = fine;
        }

        /// <summary><c>B</c>: add a manoeuvre at the hovered or pinned point.</summary>
        public bool AddNode { get; }

        /// <summary><c>Y</c>: set or clear the target (selected or hovered body).</summary>
        public bool Target { get; }

        /// <summary><c>Del</c>: delete the selected node.</summary>
        public bool DeleteNode { get; }

        /// <summary>Nudge keys pressed this frame, one bit per <see cref="PlanningNudge"/>.</summary>
        public int NudgePressed { get; }

        /// <summary>Nudge keys held, one bit per <see cref="PlanningNudge"/> (auto-repeat).</summary>
        public int NudgeHeld { get; }

        /// <summary><c>[</c>: the selected node earlier.</summary>
        public bool Earlier { get; }

        /// <summary><c>]</c>: the selected node later.</summary>
        public bool Later { get; }

        /// <summary><c>-</c>: the selected node one orbit earlier.</summary>
        public bool OrbitEarlier { get; }

        /// <summary><c>=</c>: the selected node one orbit later.</summary>
        public bool OrbitLater { get; }

        /// <summary><c>;</c>: warp to the next event (both views).</summary>
        public bool WarpToEvent { get; }

        /// <summary><c>F3</c>: cycle the map's reference grid.</summary>
        public bool Grid { get; }

        /// <summary><c>Home</c>: frame the focused object's whole drawn plan.</summary>
        public bool Frame { get; }

        /// <summary><c>Alt</c> held: steps ×10.</summary>
        public bool Coarse { get; }

        /// <summary><c>Caps Lock</c> held: steps ×0.1 (the shared fine-control verb).</summary>
        public bool Fine { get; }

        /// <summary>True when nudge key <paramref name="nudge"/> was pressed this frame.</summary>
        public bool Pressed(PlanningNudge nudge) => (NudgePressed & (1 << (int)nudge)) != 0;

        /// <summary>True while nudge key <paramref name="nudge"/> is held.</summary>
        public bool Held(PlanningNudge nudge) => (NudgeHeld & (1 << (int)nudge)) != 0;
    }
}
