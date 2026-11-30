using System;
using System.Collections.Generic;

namespace Spatium.UI.Company
{
    /// <summary>What a part of the side-on drawing is.</summary>
    public enum OutlinePartKind
    {
        /// <summary>A stage's engines: one bell an engine, in a row.</summary>
        Engines = 0,

        Tank = 1,

        /// <summary>The ring between the stages (it hides the upper stage's engine).</summary>
        Interstage = 2,

        NoseCover = 3,
    }

    /// <summary>One part of the drawing, metres from the ground up.</summary>
    public readonly struct OutlinePart
    {
        public OutlinePart(OutlinePartKind kind, int stage, double bottom, double height, double width, int count)
        {
            Kind = kind;
            Stage = stage;
            Bottom = bottom;
            Height = height;
            Width = width;
            Count = count;
        }

        public OutlinePartKind Kind { get; }

        /// <summary>0 = the booster, 1 = the upper stage; the nose cover belongs to the last.</summary>
        public int Stage { get; }

        public double Bottom { get; }
        public double Height { get; }
        public double Width { get; }

        /// <summary>Engines in an engine part; 0 otherwise.</summary>
        public int Count { get; }

        public double Top => Bottom + Height;
    }

    /// <summary>A stage as the sheet gives it to the drawing: its tank's length and width in metres, and its engines.</summary>
    public readonly struct OutlineStage
    {
        public OutlineStage(double tankLength, double diameter, int engines)
        {
            TankLength = tankLength;
            Diameter = diameter;
            Engines = engines;
        }

        public double TankLength { get; }

        /// <summary>0 when the flight side does not say how wide the stage is.</summary>
        public double Diameter { get; }

        public int Engines { get; }
    }

    /// <summary>
    /// A rocket drawn side-on from its sheet (year-one UX §4.1; S8 T5), in metres: each stage's engines under its tank, a ring between
    /// the stages, the nose cover on top. The tanks are the sheet's own lengths and widths — a longer tank is a taller drawing by exactly
    /// that — and the rest are a drawing's conventions in tank widths (the company's sheet holds no engine or nose-cover length). Pure:
    /// the element that paints it only scales.
    /// </summary>
    public sealed class RocketOutline
    {
        /// <summary>The drawing's conventions, in tank widths: how tall the engine bells, the ring between stages and the nose cover are drawn.</summary>
        public const double EngineHeight = 0.8, InterstageHeight = 0.9, NoseHeight = 2.4;

        /// <summary>A stage whose width the flight side does not give is drawn this many times narrower than the booster's tank is long.</summary>
        public const double Slenderness = 10.0;

        readonly List<OutlinePart> _parts = new List<OutlinePart>();

        RocketOutline()
        {
        }

        public IReadOnlyList<OutlinePart> Parts => _parts;

        /// <summary>From the ground to the nose cover's tip, m.</summary>
        public double Height { get; private set; }

        /// <summary>The widest part, m.</summary>
        public double Width { get; private set; }

        /// <summary>Stages bottom-up (the booster first); <paramref name="noseCover"/> draws the cover on the last.</summary>
        public static RocketOutline Of(IReadOnlyList<OutlineStage> stages, bool noseCover)
        {
            if (stages == null) throw new ArgumentNullException(nameof(stages));
            var outline = new RocketOutline();
            double fallback = stages.Count > 0 && stages[0].TankLength > 0 ? stages[0].TankLength / Slenderness : 1.0;
            double at = 0, width = fallback;
            for (int i = 0; i < stages.Count; i++)
            {
                OutlineStage stage = stages[i];
                width = stage.Diameter > 0 ? stage.Diameter : fallback;
                // The booster's bells hang under it; an upper stage's sit inside the ring that joins it to the stage below.
                outline.Add(i == 0 ? OutlinePartKind.Engines : OutlinePartKind.Interstage, i, at, (i == 0 ? EngineHeight : InterstageHeight) * width, width,
                    Math.Max(0, stage.Engines));
                at = outline.Height;
                outline.Add(OutlinePartKind.Tank, i, at, Math.Max(0, stage.TankLength), width, 0);
                at = outline.Height;
            }

            if (noseCover && stages.Count > 0)
            {
                outline.Add(OutlinePartKind.NoseCover, stages.Count - 1, at, NoseHeight * width, width, 0);
            }

            return outline;
        }

        void Add(OutlinePartKind kind, int stage, double bottom, double height, double width, int count)
        {
            _parts.Add(new OutlinePart(kind, stage, bottom, height, width, count));
            Height = bottom + height;
            Width = Math.Max(Width, width);
        }
    }
}
