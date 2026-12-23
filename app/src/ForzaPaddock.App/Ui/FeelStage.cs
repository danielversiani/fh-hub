using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ForzaPaddock.App.Pad;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The controller on the vibration page (ADR-0043): its photo, with the parts that vibrate lit in the player's accent.
    /// Still, it shows where the open effect is felt; while an effect is tried, the light beats as the motors do. A click on a
    /// trigger or a grip picks it (<see cref="Picked"/>), and the page leaves only the effects felt there. Two lines under it
    /// say what is lit. The zones are drawn on a canvas 900 wide, the photo's own width.
    /// </summary>
    internal sealed class FeelStage : Control, IMeasure
    {
        /// <summary>The four parts, in the order of <see cref="Lights"/>.</summary>
        public const int LeftTrigger = 0, RightTrigger = 1, LeftGrip = 2, RightGrip = 3;

        private const float Canvas = 900f;
        // The left side of each controller; the right side is its mirror.
        private const string XboxTrigger = "M150 78 C146 20 160 -34 196 -52 C226 -62 262 -44 282 26 Q210 36 150 78 Z";
        private const string XboxGrip = "M118 96 L87 214 L262 428 L268 458 Q200 540 128 612 Q30 606 10 500 Q16 270 118 96 Z";
        private const string SonyTrigger = "M112 118 Q104 60 134 26 Q160 2 200 10 Q232 18 230 60 L226 118 Q176 138 112 118 Z";
        private const string SonyGrip = "M112 132 Q40 190 14 300 Q0 420 104 500 Q160 430 226 340 Q300 300 284 260 Q240 150 226 130 Q170 146 112 132 Z";

        private readonly Timer _timer = new Timer { Interval = 33 };
        private readonly Stopwatch _clock = new Stopwatch();
        private readonly float[] _still = new float[4];
        private readonly float[] _lit = new float[4];
        private Func<long, XboxMotors>? _play;
        private Func<long, string>? _playNote;
        private long _playMs;
        private string _name = "", _note = "", _playName = "";
        private bool _xbox = true;

        // The pictures at the size shown now.
        private Bitmap? _photo;
        private readonly Bitmap?[] _layers = new Bitmap?[4];
        private readonly GraphicsPath?[] _zones = new GraphicsPath?[4];
        private string _made = "";
        private RectangleF _at;
        private float _k;

        public FeelStage()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            // The rows say the same to the keyboard and to the screen reader.
            SetStyle(ControlStyles.Selectable, false);
            AccessibleRole = AccessibleRole.Graphic;
            _timer.Tick += (s, e) => Step();
        }

        /// <summary>A trigger or a grip was clicked.</summary>
        public event Action<int>? Picked;

        /// <summary>The Xbox controller, or the DualSense.</summary>
        public bool Xbox
        {
            get => _xbox;
            set
            {
                if (_xbox == value) return;
                _xbox = value;
                Stop();
                Invalidate();
            }
        }

        /// <summary>The motors as the four lights, in the order of the zones.</summary>
        public static float[] Lights(XboxMotors m) => new[] { m.LeftTrigger, m.RightTrigger, m.LeftMotor, m.RightMotor };

        /// <summary>What is lit while nothing plays, and the two lines that say it.</summary>
        public void Show(float[] lights, string name, string note)
        {
            var same = _name == name && _note == note;
            for (var i = 0; i < 4; i++)
            {
                same &= _still[i] == lights[i];
                _still[i] = lights[i];
            }
            _name = name;
            _note = note;
            if (_play != null || same) return;
            Still();
        }

        /// <summary>Lights the parts as the motors would move, for <paramref name="ms"/>.</summary>
        /// <param name="note">What is happening at that moment (the second line).</param>
        public void Play(string name, Func<long, XboxMotors> at, long ms, Func<long, string> note)
        {
            _playName = name;
            _play = at;
            _playMs = ms;
            _playNote = note;
            _clock.Restart();
            _timer.Start();
            Step();
        }

        public void Stop()
        {
            if (_play == null) return;
            _play = null;
            _timer.Stop();
            Still();
        }

        private void Still()
        {
            Array.Copy(_still, _lit, 4);
            AccessibleName = _name.Length == 0 ? _note : _note.Length == 0 ? _name : _name + ", " + _note;
            Invalidate();
        }

        private void Step()
        {
            if (_play == null) return;
            var t = _clock.ElapsedMilliseconds;
            if (t >= _playMs)
            {
                Stop();
                return;
            }
            var m = Lights(_play(t));
            // A weak level is still a light one can see.
            for (var i = 0; i < 4; i++) _lit[i] = m[i] <= 0f ? 0f : 0.28f + 0.72f * Math.Min(1f, m[i]);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Dispose();
                Drop();
            }
            base.Dispose(disposing);
        }

        // ---- Places ----

        /// <summary>The photo's height on the canvas, and the room the triggers and their glow take over it.</summary>
        private float PhotoHeight => _xbox ? 633f : 510f;

        private float Above => _xbox ? 84f : 12f;

        private static int Words => Theme.S(44);

        public int HeightFor(int width) => (int)Math.Ceiling((PhotoHeight + Above) * width / Canvas) + Words;

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = ZoneAt(e.Location) >= 0 ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var zone = ZoneAt(e.Location);
            if (zone >= 0) Picked?.Invoke(zone);
        }

        private int ZoneAt(Point p)
        {
            for (var i = 0; i < 4; i++)
                if (_zones[i] != null && _zones[i]!.IsVisible(p)) return i;
            return -1;
        }

        // ---- Pictures ----

        private void Drop()
        {
            _photo?.Dispose();
            _photo = null;
            for (var i = 0; i < 4; i++)
            {
                _layers[i]?.Dispose();
                _layers[i] = null;
                _zones[i]?.Dispose();
                _zones[i] = null;
            }
        }

        private void Make()
        {
            var room = Height - Words;
            var k = Math.Min(Width / Canvas, room / (PhotoHeight + Above));
            var made = _xbox + "|" + Width + "|" + Height + "|" + Theme.Accent.ToArgb().ToString(CultureInfo.InvariantCulture);
            if (_made == made) return;
            _made = made;
            Drop();
            if (k <= 0.02f) return;
            _k = k;
            var w = Math.Max(1, (int)Math.Round(Canvas * k));
            var h = Math.Max(1, (int)Math.Round(PhotoHeight * k));
            var top = (int)Math.Round(Above * k + (room - (PhotoHeight + Above) * k) / 2f);
            _at = new RectangleF((Width - w) / 2, top, w, h);
            _photo = Photo(w, h);
            for (var i = 0; i < 4; i++)
            {
                var trigger = i < 2;
                _zones[i] = Outline(_xbox ? trigger ? XboxTrigger : XboxGrip : trigger ? SonyTrigger : SonyGrip, mirrored: i % 2 == 1);
                using (var place = new Matrix(k, 0, 0, k, _at.Left, _at.Top)) _zones[i]!.Transform(place);
                _layers[i] = _xbox && trigger ? Behind(_zones[i]!) : Over(_zones[i]!);
            }
        }

        private Bitmap? Photo(int w, int h)
        {
            Bitmap? body;
            if (_xbox)
            {
                var art = XboxPhotoArt.Get(white: true);
                body = art?.BodyFor(w / (float)art.Body.Width, out _);
            }
            else
            {
                var art = PadPhotoArt.Get();
                body = art?.BodyFor(w / (float)art.Body.Width, out _);
            }
            if (body == null) return null;
            var photo = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(photo))
            using (var edge = new ImageAttributes())
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                edge.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(body, new Rectangle(0, 0, w, h), 0, 0, body.Width, body.Height, GraphicsUnit.Pixel, edge);
            }
            return photo;
        }

        /// <summary>The light on the photo: its own shades in the accent, soft at the edges and never past the controller.</summary>
        private Bitmap Over(GraphicsPath zone)
        {
            var mask = Mask(zone, 10f * _k, Math.Max(1, (int)Math.Round(11f * _k)));
            var layer = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
            var rows = new int[Width * Height];
            var shades = _photo == null ? null : Pixels(_photo);
            int left = (int)_at.Left, top = (int)_at.Top, pw = _photo?.Width ?? 0, ph = _photo?.Height ?? 0;
            var accent = Theme.Accent;
            for (var y = 0; y < Height; y++)
                for (var x = 0; x < Width; x++)
                {
                    var a = mask[y * Width + x] / 255f;
                    if (a <= 0f || shades == null || x < left || y < top || x >= left + pw || y >= top + ph) continue;
                    var under = shades[(y - top) * pw + x - left];
                    var solid = ((under >> 24) & 0xff) / 255f;
                    if (solid <= 0f) continue;
                    a *= solid;
                    rows[y * Width + x] = Premultiplied(a, Lit(accent.R, ((under >> 16) & 0xff) / solid), Lit(accent.G, ((under >> 8) & 0xff) / solid), Lit(accent.B, (under & 0xff) / solid));
                }
            Put(layer, rows);
            return layer;
        }

        /// <summary>The Xbox's trigger, behind the photo: the whole fin in the accent and a glow round it.</summary>
        private Bitmap Behind(GraphicsPath zone)
        {
            var solid = Mask(zone, 0f, 0);
            var glow = Mask(zone, 26f * _k, Math.Max(1, (int)Math.Round(12f * _k)));
            var layer = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
            var rows = new int[Width * Height];
            var accent = Theme.Accent;
            for (var i = 0; i < rows.Length; i++)
            {
                var a = Math.Max(solid[i], glow[i] * 0.75f) / 255f;
                if (a > 0f) rows[i] = Premultiplied(a, accent.R, accent.G, accent.B);
            }
            Put(layer, rows);
            return layer;
        }

        /// <summary>A light of this strength on this shade ("hard light").</summary>
        private static float Lit(float light, float shade)
        {
            light /= 255f;
            shade = Math.Min(1f, shade / 255f);
            return 255f * (light <= 0.5f ? 2f * light * shade : 1f - 2f * (1f - light) * (1f - shade));
        }

        private static int Premultiplied(float a, float r, float g, float b) =>
            (int)Math.Round(a * 255f) << 24 | (int)(r * a) << 16 | (int)(g * a) << 8 | (int)(b * a);

        /// <summary>The zone's shape in shades of grey, wider by <paramref name="stroke"/> and blurred.</summary>
        private byte[] Mask(GraphicsPath zone, float stroke, int blur)
        {
            using (var shape = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(shape))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillPath(Brushes.White, zone);
                    if (stroke > 0f)
                        using (var pen = new Pen(Color.White, stroke) { LineJoin = LineJoin.Round }) g.DrawPath(pen, zone);
                }
                var pixels = Pixels(shape);
                var mask = new byte[pixels.Length];
                for (var i = 0; i < mask.Length; i++) mask[i] = (byte)((pixels[i] >> 24) & 0xff);
                for (var pass = 0; pass < 2 && blur > 0; pass++)
                {
                    mask = Blurred(mask, Width, Height, blur, 1, Width);
                    mask = Blurred(mask, Height, Width, blur, Width, 1);
                }
                return mask;
            }
        }

        private static byte[] Blurred(byte[] from, int length, int lines, int radius, int step, int line)
        {
            var to = new byte[from.Length];
            var span = 2 * radius + 1;
            for (var l = 0; l < lines; l++)
            {
                var at = l * line;
                var sum = 0;
                for (var i = 0; i <= radius && i < length; i++) sum += from[at + i * step];
                for (var i = 0; i < length; i++)
                {
                    to[at + i * step] = (byte)(sum / span);
                    if (i + radius + 1 < length) sum += from[at + (i + radius + 1) * step];
                    if (i - radius >= 0) sum -= from[at + (i - radius) * step];
                }
            }
            return to;
        }

        private static int[] Pixels(Bitmap picture)
        {
            var pixels = new int[picture.Width * picture.Height];
            var data = picture.LockBits(new Rectangle(0, 0, picture.Width, picture.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            picture.UnlockBits(data);
            return pixels;
        }

        private static void Put(Bitmap picture, int[] pixels)
        {
            var data = picture.LockBits(new Rectangle(0, 0, picture.Width, picture.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
            picture.UnlockBits(data);
        }

        /// <summary>A shape written as an SVG path of M, L, C, Q and Z, every point absolute.</summary>
        private static GraphicsPath Outline(string path, bool mirrored)
        {
            var words = path.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var shape = new GraphicsPath();
            var numbers = new List<float>();
            var command = 'M';
            var at = PointF.Empty;
            PointF P(int i) => new PointF(mirrored ? Canvas - numbers[i] : numbers[i], numbers[i + 1]);
            void Draw()
            {
                if (numbers.Count == 0) return;
                var end = P(numbers.Count - 2);
                if (command == 'L') shape.AddLine(at, end);
                else if (command == 'C') shape.AddBezier(at, P(0), P(2), end);
                else if (command == 'Q')
                {
                    var c = P(0);
                    shape.AddBezier(at, new PointF(at.X + (c.X - at.X) * 2f / 3f, at.Y + (c.Y - at.Y) * 2f / 3f), new PointF(end.X + (c.X - end.X) * 2f / 3f, end.Y + (c.Y - end.Y) * 2f / 3f), end);
                }
                at = end;
                numbers.Clear();
            }
            foreach (var word in words)
            {
                var number = word;
                if (char.IsLetter(word[0]))
                {
                    Draw();
                    command = word[0];
                    number = word.Substring(1);
                }
                if (number.Length > 0) numbers.Add(float.Parse(number, CultureInfo.InvariantCulture));
            }
            Draw();
            shape.CloseFigure();
            return shape;
        }

        // ---- Drawing ----

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        protected override void OnPaint(PaintEventArgs e)
        {
            Make();
            var g = e.Graphics;
            Theme.Smooth(g);
            if (_xbox)
                for (var i = 0; i < 2; i++)
                    if (_zones[i] != null)
                    {
                        using (var fin = new SolidBrush(Color.FromArgb(0x2a, 0x33, 0x38))) g.FillPath(fin, _zones[i]!);
                        using (var rim = new Pen(Theme.LightCards ? Color.FromArgb(0x12, 0x18, 0x1b) : Theme.Faint, Math.Max(1f, 3f * _k))) g.DrawPath(rim, _zones[i]!);
                        Light(g, i);
                    }
            if (_photo != null) g.DrawImage(_photo, (int)_at.Left, (int)_at.Top, _photo.Width, _photo.Height);
            for (var i = _xbox ? 2 : 0; i < 4; i++) Light(g, i);

            var name = _play != null ? _playName : _name;
            var note = _play != null ? _playNote!(_clock.ElapsedMilliseconds) : _note;
            const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            var y = Height - Words + Theme.S(4);
            TextRenderer.DrawText(g, name, Theme.BodySemibold(10f), new Rectangle(0, y, Width, Theme.S(20)), Theme.On(BackColor, Theme.Text), flags);
            TextRenderer.DrawText(g, note, Theme.Body(8.75f), new Rectangle(0, y + Theme.S(20), Width, Theme.S(18)), Theme.On(BackColor, Theme.Muted), flags);
        }

        private void Light(Graphics g, int zone)
        {
            var layer = _layers[zone];
            if (layer == null || _lit[zone] <= 0f) return;
            using (var fade = new ImageAttributes())
            {
                fade.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Min(1f, _lit[zone]) });
                g.DrawImage(layer, new Rectangle(0, 0, layer.Width, layer.Height), 0, 0, layer.Width, layer.Height, GraphicsUnit.Pixel, fade);
            }
        }
    }
}
