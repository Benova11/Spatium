using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IDesignHistory"/>: two stacks of (before, after) design pairs. Memory is estimated per step as
    /// <see cref="StepOverheadBytes"/> + <see cref="BytesPerPart"/> × parts + <see cref="BytesPerStage"/> × stages for each of
    /// the two designs; when the total passes the budget the oldest undo steps are dropped. Calibrated by measurement, not a
    /// bound: on .NET 6 a tweak step of a 297-part design retains ≈ 37.5 KB (≈ 126 B per part — each design value carries its
    /// own part list and index dictionaries, while unchanged parts are shared), and a step's "before" is the previous step's
    /// "after", so one new design per step; the estimate (2 × 64 B per part ≈ 38.3 KB) matches it within a few per cent. With
    /// the default 64 MiB a 300-part vehicle keeps about 1,700 steps.
    /// </summary>
    public sealed class DesignHistory : IDesignHistory
    {
        public const long StepOverheadBytes = 256, BytesPerPart = 64, BytesPerStage = 48;

        readonly LinkedList<KeyValuePair<VehicleDesign, VehicleDesign>> _undo = new LinkedList<KeyValuePair<VehicleDesign, VehicleDesign>>();
        readonly Stack<KeyValuePair<VehicleDesign, VehicleDesign>> _redo = new Stack<KeyValuePair<VehicleDesign, VehicleDesign>>();
        readonly long _budget;
        long _bytes;

        public DesignHistory(AssemblySettings settings)
        {
            _budget = settings.UndoMemoryBudgetBytes;
        }

        public int UndoCount => _undo.Count;
        public int RedoCount => _redo.Count;
        /// <summary>The estimated memory the history holds, bytes.</summary>
        public long EstimatedBytes => _bytes;

        public void Record(VehicleDesign before, VehicleDesign after)
        {
            while (_redo.Count > 0)
            {
                _bytes -= Cost(_redo.Pop());
            }

            var step = new KeyValuePair<VehicleDesign, VehicleDesign>(before, after);
            _undo.AddLast(step);
            _bytes += Cost(step);
            while (_bytes > _budget && _undo.Count > 1)
            {
                _bytes -= Cost(_undo.First.Value);
                _undo.RemoveFirst();
            }
        }

        public bool TryUndo(out VehicleDesign design)
        {
            if (_undo.Count == 0)
            {
                design = null;
                return false;
            }

            KeyValuePair<VehicleDesign, VehicleDesign> step = _undo.Last.Value;
            _undo.RemoveLast();
            _redo.Push(step);
            design = step.Key;
            return true;
        }

        public bool TryRedo(out VehicleDesign design)
        {
            if (_redo.Count == 0)
            {
                design = null;
                return false;
            }

            KeyValuePair<VehicleDesign, VehicleDesign> step = _redo.Pop();
            _undo.AddLast(step);
            design = step.Value;
            return true;
        }

        public void Clear()
        {
            _undo.Clear();
            _redo.Clear();
            _bytes = 0;
        }

        static long Cost(KeyValuePair<VehicleDesign, VehicleDesign> step) =>
            StepOverheadBytes + Size(step.Key) + Size(step.Value);

        static long Size(VehicleDesign design) => design == null ? 0 : BytesPerPart * design.Parts.Count + BytesPerStage * design.Stages.Count;
    }
}
