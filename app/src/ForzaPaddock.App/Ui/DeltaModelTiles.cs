using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.Core.Delta;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The delta bar's models in miniature, under the list with their names (2026-12-19): a click, or the arrow keys, picks
    /// one. Each shows its shipped look, not the player's colours: a picture to tell the models apart. Drawn once.
    /// </summary>
    internal sealed class DeltaModelTiles : Control, IMeasure
    {
        private static readonly DeltaModel[] Models = Enum.GetValues(typeof(DeltaModel)).Cast<DeltaModel>().ToArray();
        private const int Columns = 2;
        private readonly Dictionary<DeltaModel, Bitmap> _pictures = new Dictionary<DeltaModel, Bitmap>();
        private string _value = nameof(DeltaModel.Ruler);
        private int _hover = -1;
        /// <summary>The window's accent the pictures were drawn with (the wide card has a mark in it).</summary>
        private Color _accent;

        public DeltaModelTiles()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            AccessibleRole = AccessibleRole.List;
            AccessibleName = T.Get("deltabar.models.preview");
            AccessibleDescription = NameOf(0);
        }

        public event EventHandler? ValueChanged;

        /// <summary>The model chosen, a <see cref="DeltaModel"/> name.</summary>
        public string Value => _value;

        public void SetQuietly(string value)
        {
            _value = value;
            AccessibleDescription = NameOf(Math.Max(0, Chosen));
            Invalidate();
        }

        private int Chosen => Array.FindIndex(Models, m => m.ToString() == _value);

        private static string NameOf(int index) => T.Get("deltabar.model." + Models[index]);

        private static int Gap => Theme.S(8);

        private static int NameHeight => Theme.S(20);

        private static int PictureHeight(int tile) => (int)(tile * 0.34f);

        public int HeightFor(int width)
        {
            var tile = (width - Gap) / Columns;
            var rows = (Models.Length + Columns - 1) / Columns;
            return rows * (PictureHeight(tile) + NameHeight + Gap) + Theme.S(4);
        }

        private Rectangle TileAt(int index)
        {
            var tile = (Width - Gap) / Columns;
            return new Rectangle(index % Columns * (tile + Gap), index / Columns * (PictureHeight(tile) + NameHeight + Gap) + Theme.S(2), tile, PictureHeight(tile) + NameHeight);
        }

        private int Under(Point p)
        {
            for (var i = 0; i < Models.Length; i++)
                if (TileAt(i).Contains(p)) return i;
            return -1;
        }

        private void Pick(int index)
        {
            if (index < 0 || index >= Models.Length || index == Chosen) return;
            SetQuietly(Models[index].ToString());
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var over = Under(e.Location);
            if (over == _hover) return;
            _hover = over;
            Cursor = over < 0 ? Cursors.Default : Cursors.Hand;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            Pick(Under(e.Location));
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Up || keyData == Keys.Down || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            var step = e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Up ? -Columns : e.KeyCode == Keys.Down ? Columns : 0;
            if (step == 0) return;
            e.Handled = true;
            Pick(Chosen + step);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Drop();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            CardGround.Paint(g, this);
            var chosen = Chosen;
            if (_accent != BoxPainter.CardAccent)
            {
                Drop();
                _accent = BoxPainter.CardAccent;
            }
            for (var i = 0; i < Models.Length; i++)
            {
                var tile = TileAt(i);
                var picture = new Rectangle(tile.Left, tile.Top, tile.Width, tile.Height - NameHeight);
                if (picture.Width < 8 || picture.Height < 8) return;
                Theme.Copy(g, Picture(Models[i], picture.Size), picture.Left, picture.Top);
                var on = i == chosen;
                var frame = RectangleF.Inflate(picture, -1f, -1f);
                Theme.Line(g, frame, Theme.FieldCorner, on ? Theme.Accent : i == _hover ? Theme.Muted : Theme.Border, on ? 2f : 1f);
                if (on && Focused && ShowFocusCues) Theme.Line(g, RectangleF.Inflate(frame, -Theme.Sf(4), -Theme.Sf(4)), Theme.FieldCorner - Theme.Sf(4), Theme.Text, 1.5f);
                TextRenderer.DrawText(g, NameOf(i), Theme.Body(8.5f), new Rectangle(tile.Left, picture.Bottom + Theme.S(2), tile.Width, NameHeight), on ? Theme.Text : Theme.Muted,
                                      TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
        }

        /// <summary>A model over a dark road: drawn at twice the size and made smaller once, so its thin lines stay, with its corners round.</summary>
        private Bitmap Picture(DeltaModel model, Size size)
        {
            if (_pictures.TryGetValue(model, out var known)) return known;
            var design = new DeltaBarDesign { model = model.ToString() };
            design.Clean();
            var big = new Size(size.Width * 2, size.Height * 2);
            using (var drawn = new Bitmap(big.Width, big.Height, PixelFormat.Format32bppPArgb))
            using (var small = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
            using (var s = Graphics.FromImage(small))
            using (var g = Graphics.FromImage(drawn))
            {
                using (var sky = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(Point.Empty, big), Color.FromArgb(52, 64, 78), Color.FromArgb(30, 34, 36), 90f))
                    g.FillRectangle(sky, 0, 0, big.Width, big.Height);
                var room = RectangleF.Inflate(new RectangleF(PointF.Empty, big), -big.Width * 0.04f, -big.Height * 0.08f);
                var width = (int)Math.Min(room.Width, room.Height / design.Aspect);
                var height = (int)Math.Round(width * design.Aspect);
                DeltaBarPainter.Paint(g, new RectangleF((big.Width - width) / 2, (big.Height - height) / 2, width, height), design, DeltaBarDemo.Still(design.Top), 0.0);
                s.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                s.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                s.DrawImage(drawn, new Rectangle(Point.Empty, size));
                return _pictures[model] = Theme.Rounded(small, RectangleF.Inflate(new RectangleF(PointF.Empty, size), -1f, -1f), Theme.FieldCorner);
            }
        }

        private void Drop()
        {
            foreach (var picture in _pictures.Values) picture.Dispose();
            _pictures.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Drop();
            base.Dispose(disposing);
        }
    }
}
