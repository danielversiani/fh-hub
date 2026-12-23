using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Speedo.Light;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// What one place keeps between its pictures of a speedometer of light (a box on the screen, the same box in OBS, the
    /// settings page): the composer, made at the first picture. Everything here runs on the window's thread.
    /// </summary>
    internal sealed class LightShelf : IDisposable
    {
        private IDisposable? _composer;

        /// <summary>The composer, as the type that does not name Skia (this class is made before it is loaded).</summary>
        public T Composer<T>(Func<T> make) where T : class, IDisposable => (T)(_composer ??= make());

        /// <summary>Lets go of the pictures; the next one makes them again.</summary>
        public void Dispose()
        {
            _composer?.Dispose();
            _composer = null;
        }
    }

    /// <summary>Puts a speedometer of light on a window's picture: the bridge between the app's drawing (GDI+) and the models.</summary>
    internal static class LightPainter
    {
        /// <summary>For the places that draw one now and then (the gallery, the checks).</summary>
        private static readonly LightShelf Shared = new LightShelf();

        public static bool Is(SpeedoDesign d) => d.Layout == SpeedoLayout.Light && d.light != null;

        /// <summary>
        /// Draws it in <paramref name="frame"/> (in pixels, or scaled by the graphics). False when Skia is not here: the
        /// caller then draws another model.
        /// </summary>
        /// <param name="textScale">The box's own text size (the A− and A+ keys while placing the boxes), times the player's in the model.</param>
        public static bool Paint(Graphics g, RectangleF frame, SpeedoDesign d, LightState t, SpeedoUnits units, LightShelf? shelf = null, BoxPicture? picture = null, float textScale = 1f)
        {
            if (!Is(d) || !SkiaHost.Ready) return false;
            if (picture != null)
                using (var path = new GraphicsPath())
                {
                    path.AddRectangle(frame);
                    Overlay.ImageArt.PaintBackground(g, path, picture);
                }
            Draw(g, frame, d.light!, t, units, shelf ?? Shared, textScale);
            return true;
        }

        private static SkiaSharp.SKColor Sk(Color c) => new SkiaSharp.SKColor(c.R, c.G, c.B);

        private static void Draw(Graphics g, RectangleF frame, LightSetup setup, LightState t, SpeedoUnits units, LightShelf shelf, float textScale)
        {
            // At the size it has on the screen, whatever the graphics' scale: drawn smaller and stretched, it would blur.
            float scale;
            using (var m = g.Transform) scale = (float)Math.Sqrt(Math.Abs(m.Elements[0] * m.Elements[3] - m.Elements[1] * m.Elements[2]));
            int w = Math.Max(1, (int)Math.Round(frame.Width * scale)), h = Math.Max(1, (int)Math.Round(frame.Height * scale));
            Kit.Portuguese = T.Portuguese;
            var model = LightModel.Of(setup.model);
            var ink = LightInk.From(model, setup.For(t.Mode));
            // The app's units (Settings › Unidades, 2026-12-21): the boost's own, no longer psi with mph and bar with km/h.
            ink.Unit = units.Mph ? 1 / 1.609344 : 1;
            ink.UnitName = units.SpeedLabel;
            ink.PowerName = SpeedoUnits.LabelOf(units.Power);
            ink.BoostName = units.BoostLabel;
            ink.BoostPlaces = ForzaPaddock.Core.Measure.UnitText.BoostDecimals(units.Choice.boost);
            ink.Feet = units.Choice.InMiles;
            // The delta as the delta bar has it, and the ghost in the radar's colour (T8).
            var bar = Overlay.BoxPainter.DeltaLook;
            ink.Faster = Sk(SpeedoPainter.ColourOf(bar.fasterColour));
            ink.Slower = Sk(SpeedoPainter.ColourOf(bar.slowerColour));
            ink.Decimals = Math.Max(1, Math.Min(3, bar.decimals));
            ink.Ghost = Sk(SpeedoPainter.GhostColour);
            ink.TextScale *= textScale > 0 ? textScale : 1;
            var picture = shelf.Composer(() => new LightComposer()).Paint(model, t, ink, w, h);
            using (var bitmap = new Bitmap(picture.Width, picture.Height, picture.RowBytes, PixelFormat.Format32bppPArgb, picture.Pixels))
            {
                var state = g.Save();
                g.CompositingMode = CompositingMode.SourceOver;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                if (scale == 1f) g.DrawImage(bitmap, new Rectangle((int)Math.Round(frame.X), (int)Math.Round(frame.Y), picture.Width, picture.Height));
                else g.DrawImage(bitmap, frame);
                g.Restore(state);
            }
            GC.KeepAlive(picture);
        }

        /// <summary>The scenery behind it in the settings page and the gallery (the mock-up's), or false without Skia.</summary>
        public static bool Scene(Graphics g, Rectangle to, RectangleF whole, string scene)
        {
            if (!SkiaHost.Ready || to.Width < 1 || to.Height < 1) return false;
            DrawScene(g, to, whole, scene);
            return true;
        }

        private static void DrawScene(Graphics g, Rectangle to, RectangleF whole, string scene)
        {
            using (var layer = new Layer(to.Width, to.Height))
            {
                var c = layer.C;
                c.Translate(whole.X - to.X, whole.Y - to.Y);
                LightScene.Of(scene).Paint(c, whole.Width, whole.Height);
                Ctx.EndPicture();
                using (var bitmap = new Bitmap(layer.Width, layer.Height, layer.RowBytes, PixelFormat.Format32bppPArgb, layer.Pixels))
                    g.DrawImageUnscaled(bitmap, to.X, to.Y);
            }
        }

        public static IEnumerable<(string key, string name)> Scenes
        {
            get
            {
                Kit.Portuguese = T.Portuguese;
                foreach (var s in LightScene.All) yield return (s.Key, s.Name);
            }
        }

        /// <summary>
        /// What the picture shows, to skip drawing the same one again (the steps are finer than a pixel moves on a large
        /// box). Nothing moves by itself but the pulses, whose clock the caller adds.
        /// </summary>
        public static string Signature(LightState t) => string.Join("/", (int)(t.Prog * 4000), (int)((t.Delta ?? -99) * 200), (int)((t.LapTime ?? -1) * 20), (int)(t.Gx * 60), (int)(t.Gz * 60),
            (int)(t.Drift * 4), (int)(t.Bank * 4), (int)(t.Pitch * 4), (int)(t.Steer * 40), (int)(t.Shift * 60), t.ShiftNow, t.Tc, t.Abs, t.Stab, t.Handbrake, (int)t.Mode, t.Cls, t.Pi,
            (int)((t.Ghost?.Ahead ?? 999) * 4), (int)((t.Ghost?.Side ?? 0) * 8), (int)((t.Ghost?.Gap ?? 0) * 100), System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(t.Track),
            (int)(t.DeltaRef ?? (Core.Delta.GhostRef)(-1)), t.DeltaUnsure, (int)((t.Marks?.Rpm ?? -1) / 25), (int)((t.Marks?.Speed ?? -1) * 2), t.Marks?.Gear ?? "");
    }
}
