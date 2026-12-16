using System;
using System.Collections.Generic;

namespace ForzaPaddock.Core.Presets
{
    /// <summary>A rectangle in screen pixels, its right and bottom edges outside it (like Windows' RECT), for <see cref="GridSnap"/>.</summary>
    public readonly struct SnapRect : IEquatable<SnapRect>
    {
        public SnapRect(int left, int top, int right, int bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        public int Left { get; }
        public int Top { get; }
        public int Right { get; }
        public int Bottom { get; }
        public int Width => Right - Left;
        public int Height => Bottom - Top;
        public int CentreX => Left + (Right - Left) / 2;
        public int CentreY => Top + (Bottom - Top) / 2;

        public bool Equals(SnapRect other) => Left == other.Left && Top == other.Top && Right == other.Right && Bottom == other.Bottom;

        public override bool Equals(object? obj) => obj is SnapRect other && Equals(other);

        public override int GetHashCode() => ((Left * 397 ^ Top) * 397 ^ Right) * 397 ^ Bottom;

        public override string ToString() => Left + "," + Top + " " + Width + "x" + Height;
    }

    /// <summary>
    /// The edit grid's magnet (the owner, 2026-12-15: "um grid que aparece no modo editar overlays pra ajudar a posicionar e
    /// centralizar os overlays na tela", with "Com ímã"): while the boxes are placed, a box dragged or resized near a line
    /// lands on it. The lines are the screen's centre lines, its edges, the other boxes' edges and centres and, with the grid
    /// shown, the grid's lines, drawn from the screen's centre outwards so the centre is always one. Pure geometry in screen
    /// pixels: the overlay window asks it at every step of the drag, and holding Alt skips it there.
    /// </summary>
    public static class GridSnap
    {
        /// <summary>The grid's sizes offered, in pixels (the agent's suggestion: from fine to coarse).</summary>
        public static readonly int[] SizeChoices = { 8, 16, 24, 32, 48, 64 };

        /// <summary>The grid's size by default (the agent's suggestion).</summary>
        public const int DefaultSize = 32;

        /// <summary>A size from <see cref="SizeChoices"/>, or <see cref="DefaultSize"/> for anything else (an old or edited file).</summary>
        public static int CleanSize(int size) => Array.IndexOf(SizeChoices, size) >= 0 ? size : DefaultSize;

        /// <summary>
        /// How near (px) an edge must come to a line to land on it: 8 px on a 1080p screen, more on a taller one (11 on
        /// 1440p), never under 6 (the agent's suggestion: enough to catch, little enough to place a box anywhere).
        /// </summary>
        public static int Reach(int screenHeight) => Math.Max(6, (int)Math.Round(8.0 * Math.Max(0, screenHeight) / 1080.0));

        /// <summary>The middle of a span, as the grid and the snap take it (whole pixels, rounded down).</summary>
        public static int Middle(int start, int end) => start + (end - start) / 2;

        /// <summary>
        /// The grid's lines across a span (a screen's left to right, or top to bottom): the middle, then every
        /// <paramref name="size"/> px on both sides of it, inside the span. In order, from the start.
        /// </summary>
        public static List<int> Lines(int start, int end, int size)
        {
            var lines = new List<int>();
            if (end <= start) return lines;
            size = Math.Max(2, size);
            var middle = Middle(start, end);
            var first = middle - (middle - start) / size * size;
            for (var at = first; at < end; at += size) lines.Add(at);
            return lines;
        }

        /// <summary>
        /// Where a box being dragged lands: its left edge, centre or right edge on the nearest line across, and its top,
        /// centre or bottom on the nearest line down, each within <paramref name="reach"/> px; otherwise where it was put.
        /// The screen's edges and centre lines and the other boxes win over the grid's lines (they are what the player lines
        /// boxes up with); the grid counts only when it is shown (<paramref name="grid"/>).
        /// </summary>
        public static SnapRect Move(SnapRect box, SnapRect screen, IReadOnlyList<SnapRect> others, int size, bool grid, int reach)
        {
            var dx = Pull(new[] { box.Left, box.CentreX, box.Right }, StrongAcross(screen, others), grid ? Lines(screen.Left, screen.Right, size) : null, reach);
            var dy = Pull(new[] { box.Top, box.CentreY, box.Bottom }, StrongDown(screen, others), grid ? Lines(screen.Top, screen.Bottom, size) : null, reach);
            return new SnapRect(box.Left + (dx ?? 0), box.Top + (dy ?? 0), box.Right + (dx ?? 0), box.Bottom + (dy ?? 0));
        }

        /// <summary>
        /// Where a box being resized by its bottom-right corner (the only grip the boxes have) lands: its right edge and its
        /// bottom on the nearest lines, as in <see cref="Move"/>. A box that keeps its shape (<paramref name="aspect"/>, height
        /// over width: the speedometers, the delta bar) takes the nearer of the two and the other edge follows it. Never
        /// narrower or lower than <paramref name="minWidth"/> × <paramref name="minHeight"/> because of the magnet.
        /// </summary>
        public static SnapRect Resize(SnapRect box, SnapRect screen, IReadOnlyList<SnapRect> others, int size, bool grid, int reach,
                                      double? aspect = null, int minWidth = 1, int minHeight = 1)
        {
            var dx = Pull(new[] { box.Right }, StrongAcross(screen, others), grid ? Lines(screen.Left, screen.Right, size) : null, reach);
            var dy = Pull(new[] { box.Bottom }, StrongDown(screen, others), grid ? Lines(screen.Top, screen.Bottom, size) : null, reach);
            if (dx.HasValue && box.Width + dx.Value < Math.Max(1, minWidth)) dx = null;
            if (dy.HasValue && box.Height + dy.Value < Math.Max(1, minHeight)) dy = null;
            if (!(aspect is double shape) || shape <= 0.0)
                return new SnapRect(box.Left, box.Top, box.Right + (dx ?? 0), box.Bottom + (dy ?? 0));
            // The shape is kept: the edge nearer its line wins, the other follows it.
            var byWidth = dx.HasValue && (!dy.HasValue || Math.Abs(dx.Value) <= Math.Abs(dy.Value));
            if (byWidth)
            {
                var width = box.Width + dx!.Value;
                return new SnapRect(box.Left, box.Top, box.Left + width, box.Top + (int)Math.Round(width * shape));
            }
            if (dy.HasValue)
            {
                var height = box.Height + dy.Value;
                var width = Math.Max(Math.Max(1, minWidth), (int)Math.Round(height / shape));
                return new SnapRect(box.Left, box.Top, box.Left + width, box.Top + height);
            }
            return box;
        }

        /// <summary>The lines across that win over the grid: the screen's edges and centre, and the other boxes' edges and centres.</summary>
        private static List<int> StrongAcross(SnapRect screen, IReadOnlyList<SnapRect> others)
        {
            var lines = new List<int> { screen.Left, screen.CentreX, screen.Right };
            if (others != null)
                foreach (var o in others)
                {
                    lines.Add(o.Left);
                    lines.Add(o.CentreX);
                    lines.Add(o.Right);
                }
            return lines;
        }

        /// <summary>The same down the screen.</summary>
        private static List<int> StrongDown(SnapRect screen, IReadOnlyList<SnapRect> others)
        {
            var lines = new List<int> { screen.Top, screen.CentreY, screen.Bottom };
            if (others != null)
                foreach (var o in others)
                {
                    lines.Add(o.Top);
                    lines.Add(o.CentreY);
                    lines.Add(o.Bottom);
                }
            return lines;
        }

        /// <summary>
        /// The shift that puts one of the box's <paramref name="edges"/> on the nearest line within <paramref name="reach"/>:
        /// a strong line first, else a grid line; null when none is near.
        /// </summary>
        private static int? Pull(int[] edges, List<int> strong, List<int>? grid, int reach)
        {
            return Nearest(edges, strong, reach) ?? (grid != null ? Nearest(edges, grid, reach) : null);
        }

        private static int? Nearest(int[] edges, List<int> lines, int reach)
        {
            int? best = null;
            foreach (var edge in edges)
                foreach (var line in lines)
                {
                    var shift = line - edge;
                    if (Math.Abs(shift) > reach) continue;
                    if (!best.HasValue || Math.Abs(shift) < Math.Abs(best.Value)) best = shift;
                }
            return best;
        }
    }
}
