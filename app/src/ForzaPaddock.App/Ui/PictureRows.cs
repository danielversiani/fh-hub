using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// One overlay's background picture (the owner, 2026-12-14: "pode entrar como fundo de um overlay com transparência
    /// configurável", and "nas outras caixas dos outros overlays"), on the overlay's own tab, under its own opacity: the
    /// picture's name, a button to pick one (PNG, JPG, BMP or GIF, animated or not; the app keeps its own copy, as for the
    /// picture boxes) and one to take it out, a line for what happened, then how it fills the box and its own opacity.
    /// The picture is kept in the box's style (<see cref="BoxStyle.ownPicture"/>), so the preset's snapshot carries it.
    /// The Speedometer tab moves these rows to the speedometer picked (<see cref="Kind"/>).
    /// </summary>
    internal sealed class PictureRows
    {
        private readonly MainForm _app;
        private readonly Func<BoxStyle> _style;
        private BoxKind _kind;
        private readonly Action _changed;
        private readonly Action? _keep;
        private readonly TextBlock _name;
        private readonly PillButton _remove;
        private readonly TextBlock _message;
        private readonly ChoiceRow _fill;
        private readonly SliderRow _opacity;
        private readonly Timer _saveTimer = new Timer { Interval = 400 };
        private int _version = -1;
        private bool _loading;

        /// <param name="style">The style the picture is kept in (read each time: it can be replaced).</param>
        /// <param name="changed">Called after each change (to draw the example again).</param>
        /// <param name="add">Puts a row where it belongs.</param>
        /// <param name="keep">
        /// How a change is kept: null for the standard boxes' style (settings.json, written a moment after the last
        /// change); the delta bar's page keeps its own design through <paramref name="changed"/>, so it passes a no-op.
        /// </param>
        public PictureRows(MainForm app, Func<BoxStyle> style, BoxKind kind, Action changed, Func<Control, Control> add, Action? keep = null)
        {
            _app = app;
            _style = style;
            _kind = kind;
            _changed = changed;
            _keep = keep;
            add(new TextBlock(T.Get("boxpicture.title"), Theme.BodySemibold(9.5f)) { SingleLine = true });
            add(new TextBlock(T.Format("boxpicture.description", ImageBoxes.MaxBytes / (1024 * 1024)), Theme.Body(9f), Theme.Muted));
            // On more lines when a GIF's line says why it shows its first frame only.
            _name = (TextBlock)add(new TextBlock("", Theme.Body(9f)));
            var buttons = (Row)add(new Row { Gap = Theme.S(10) });
            buttons.Add(new PillButton(T.Get("images.pick"), PillKind.Secondary, Theme.Glyph.Import, (s, e) => Pick()));
            _remove = buttons.Add(new PillButton(T.Get("images.remove"), PillKind.Danger, Theme.Glyph.Delete, (s, e) => Remove()));
            _message = (TextBlock)add(new TextBlock("", Theme.Body(9f), Theme.Muted));
            _fill = (ChoiceRow)add(new ChoiceRow(T.Get("boxpicture.fill"),
                Enum.GetNames(typeof(PictureFill)).Select(n => (n, T.Get("boxpicture.fill." + n)))) { Help = T.Help("boxpicture.fill") });
            _fill.ValueChanged += (s, e) =>
            {
                if (_loading || !Enum.TryParse(_fill.Value, out PictureFill fill)) return;
                Style.SetPictureFill(_kind, fill);
                Changed();
            };
            _opacity = (SliderRow)add(new SliderRow(T.Get("boxpicture.opacity"), 0, 100, 1, v => v.ToString("0", T.Culture) + "%") { Help = T.Help("boxpicture.opacity") });
            _opacity.ValueChanged += (s, e) =>
            {
                if (_loading) return;
                Style.SetPictureOpacity(_kind, _opacity.Value / 100f);
                Changed();
            };
            _saveTimer.Tick += (s, e) =>
            {
                _saveTimer.Stop();
                _app.SaveSettings();
            };
        }

        private BoxStyle Style => _style();

        /// <summary>The overlay the rows set (the Speedometer tab's pick, from one speedometer to another).</summary>
        public BoxKind Kind
        {
            get => _kind;
            set
            {
                _kind = value;
                Load();
            }
        }

        /// <summary>Shows the saved values (when the tab opens, and after a change of speedometer).</summary>
        public void Load()
        {
            _loading = true;
            var picture = Style.PictureOf(_kind);
            _fill.SetQuietly((picture?.Fill ?? BoxPicture.DefaultFill).ToString());
            _opacity.SetQuietly((picture?.Opacity ?? BoxPicture.DefaultOpacity) * 100f);
            _loading = false;
            Say("", Theme.Muted);
            Show();
        }

        /// <summary>A few times a second while the tab shows: the picture's line follows what is read and made of it.</summary>
        public void Tick()
        {
            if (_version == ImageArt.Version) return;
            _version = ImageArt.Version;
            Show();
        }

        private void Pick()
        {
            if (!(PickFile(_name.FindForm()) is string path)) return;
            var kind = _kind;
            Say(T.Get("images.reading"), Theme.Muted);
            ImageArt.ImportAsync(path).ContinueWith(t => Back(() =>
            {
                if (t.Status != TaskStatus.RanToCompletion)
                {
                    Say(T.Get("images.notPicture"), Theme.Bad);
                    return;
                }
                var (made, problem) = t.Result;
                if (made == null)
                {
                    Say(problem, Theme.Bad);
                    return;
                }
                var before = Style.PictureOf(kind)?.image ?? "";
                Style.SetPicture(kind, made);
                Changed();
                // The copy of the picture before goes, unless another box, a preset's snapshot or a draft shows it.
                if (before.Length > 0 && before != made) ImageArt.Release(before, _app.ImagesInUse());
                Show();
                Say(T.Get("boxpicture.added"), Theme.Ok);
            }), TaskScheduler.Default);
        }

        private void Remove()
        {
            var before = Style.PictureOf(_kind)?.image ?? "";
            if (before.Length == 0) return;
            Style.SetPicture(_kind, "");
            Changed();
            ImageArt.Release(before, _app.ImagesInUse());
            Show();
            Say(T.Get("images.removed"), Theme.Muted);
        }

        /// <summary>The file dialog for a picture (the kinds the app reads), or null.</summary>
        internal static string? PickFile(IWin32Window? owner)
        {
            var kinds = string.Join(";", ImageBoxes.Extensions.Select(e => "*" + e));
            using (var dialog = new OpenFileDialog { Title = T.Get("images.pick"), Filter = T.Get("images.filter") + " (" + kinds + ")|" + kinds, CheckFileExists = true })
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileName : null;
        }

        /// <summary>
        /// A picture's line: its name as the player knows it, its size once read and, for a GIF, its frames, or why it
        /// shows its first frame only. Also the picture boxes'.
        /// </summary>
        internal static string Describe(string name, string none)
        {
            if (name.Length == 0) return none;
            if (ImageArt.Broken(name)) return T.Format("images.broken", ImageBoxes.ShownName(name));
            var size = ImageArt.SizeOf(name);
            if (size.IsEmpty) return ImageBoxes.ShownName(name);
            var text = T.Format("images.name", ImageBoxes.ShownName(name), size.Width, size.Height);
            var (fileFrames, frames, still) = ImageArt.MotionOf(name);
            if (still.Length > 0) return text + " · " + T.Format("images.still." + still, fileFrames, PictureMotion.MaxFrames);
            return frames > 1 ? text + " · " + T.Format("images.animated", frames) : text;
        }

        private void Show()
        {
            var picture = Style.PictureShown(_kind);
            var text = Describe(picture?.image ?? "", T.Get("boxpicture.none"));
            if (_name.Text != text)
            {
                _name.Text = text;
                _name.Parent?.PerformLayout();
                _name.Invalidate();
            }
            _remove.Enabled = picture != null;
            // How it fills the box and its opacity mean something once there is a picture.
            _fill.Enabled = picture != null;
            _opacity.Enabled = picture != null;
        }

        private void Say(string text, Color colour)
        {
            if (_message.Text == text && _message.ForeColor == colour) return;
            _message.Text = text;
            _message.ForeColor = colour;
            _message.Parent?.PerformLayout();
            _message.Invalidate();
        }

        private void Changed()
        {
            _changed();
            if (_keep != null)
            {
                _keep();
                return;
            }
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        /// <summary>Back on the window's thread, once the picture is read (the window may have closed meanwhile).</summary>
        private void Back(Action action)
        {
            if (_name.IsDisposed || !_name.IsHandleCreated) return;
            try
            {
                _name.BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // The window closed meanwhile.
            }
        }
    }
}
