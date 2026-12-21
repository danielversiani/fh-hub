using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Ui
{
    /// <summary>The picture boxes' options (a player's suggestion, passed on by the owner on 2026-12-14), in the Layout tab.</summary>
    internal sealed partial class BoxPanel
    {
        private TextBlock? _pictureName;
        private TextBlock? _pictureMessage;
        private PillButton? _pictureRemove;
        private int _pictureVersion = -1;
        private long _pictureStamp;

        /// <summary>
        /// The picture: its name and size, a button to pick one (it takes the place of the one before) and one to take
        /// it out, a line for what happened, the kinds of file taken, then the background behind it.
        /// </summary>
        private void ImageOptions(Stack into)
        {
            // On more lines when a GIF's line says why it shows its first frame only.
            _pictureName = into.Add(new TextBlock("", Theme.BodySemibold(9.5f)));
            var buttons = into.Add(new Row { Gap = Theme.S(10) });
            buttons.Add(new PillButton(T.Get("images.pick"), PillKind.Primary, Theme.Glyph.Import, (s, e) => PickPicture()));
            _pictureRemove = buttons.Add(new PillButton(T.Get("images.remove"), PillKind.Danger, Theme.Glyph.Delete, (s, e) => RemovePicture()));
            _pictureMessage = into.Add(new TextBlock("", Theme.Body(9f), Theme.Muted));
            into.Add(new TextBlock(T.Format("images.kinds", ImageBoxes.MaxBytes / (1024 * 1024)), Theme.Body(9f), Theme.Muted));
            Check(into, "boxopts.imageBackground", o => o.ImageBackgroundOf(_kind), (o, v) => o.SetImageBackground(_kind, v));
            _loaders.Add(o =>
            {
                SayPicture("", Theme.Muted);
                ShowPicture(o);
            });
        }

        private void PickPicture()
        {
            if (!(PictureRows.PickFile(this) is string path)) return;
            SayPicture(T.Get("images.reading"), Theme.Muted);
            ImageArt.ImportAsync(path).ContinueWith(t => Back(() =>
            {
                if (t.Status != TaskStatus.RanToCompletion)
                {
                    SayPicture(T.Get("images.notPicture"), Theme.Bad);
                    return;
                }
                var (made, problem) = t.Result;
                if (made == null)
                {
                    SayPicture(problem, Theme.Bad);
                    return;
                }
                string name = made;
                var options = _app.Settings.BoxOptions!;
                var before = options.ImageOf(_kind);
                Change(o => o.SetImage(_kind, name));
                // The copy of the picture before goes, unless another box, a preset's snapshot or a draft shows it (2026-12-14).
                if (before.Length > 0 && before != name) ImageArt.Release(before, _app.ImagesInUse());
                // A picture just picked is one to see: the box goes on screen (the agent's suggestion), the preset marked changed.
                if (_app.Setup.Find(_kind) == null) _app.SetBox(_kind, true);
                ShowPicture(options);
                SayPicture(T.Get("images.added"), Theme.Accent);
            }), TaskScheduler.Default);
        }

        private void RemovePicture()
        {
            var options = _app.Settings.BoxOptions!;
            var before = options.ImageOf(_kind);
            if (before.Length == 0) return;
            Change(o => o.SetImage(_kind, ""));
            ImageArt.Release(before, _app.ImagesInUse());
            ShowPicture(options);
            SayPicture(T.Get("images.removed"), Theme.Muted);
        }

        /// <summary>
        /// The picture's name as the player knows it and its size once read (for a GIF, its frames, or why it shows its
        /// first frame only), or that there is none.
        /// </summary>
        private void ShowPicture(BoxOptions o)
        {
            if (_pictureName == null || _pictureRemove == null) return;
            var name = o.ImageOf(_kind);
            var text = PictureRows.Describe(name, T.Get("images.none"));
            if (_pictureName.Text != text)
            {
                _pictureName.Text = text;
                _pictureName.Parent?.PerformLayout();
                _pictureName.Invalidate();
            }
            _pictureRemove.Enabled = name.Length > 0;
        }

        private void SayPicture(string text, Color colour)
        {
            if (_pictureMessage == null) return;
            _pictureMessage.Text = text;
            _pictureMessage.ForeColor = colour;
            _pictureMessage.Parent?.PerformLayout();
            _pictureMessage.Invalidate();
        }

        /// <summary>
        /// A picture box's example is drawn again (and the picture's line written again) only when a picture is read,
        /// picked, made at a size or taken out (<see cref="ImageArt.Version"/>), and, for an animated GIF (2026-12-14), as
        /// its picture or its background picture shows another frame: at the app's ten ticks a second, so the example
        /// moves slower than the box over the game, which follows the GIF up to 30 frames a second.
        /// </summary>
        private void PictureTick()
        {
            if (_pictureName == null) return;
            var stamp = ImageArt.Stamp(_app.Settings.BoxOptions!.ImageOf(_kind)) * 31 +
                        ImageArt.Stamp((_app.Settings.Boxes ?? BoxStyle.Standard()).PictureShown(_kind)?.image);
            if (_pictureVersion == ImageArt.Version && stamp == _pictureStamp) return;
            if (_pictureVersion != ImageArt.Version) ShowPicture(_app.Settings.BoxOptions!);
            _pictureVersion = ImageArt.Version;
            _pictureStamp = stamp;
            _live.Invalidate();
        }

        /// <summary>
        /// Draws the still example again: the Layout tab's shared background or whole box's opacity changed, which the
        /// picture follows (the review of 2026-12-14).
        /// </summary>
        public void RedrawExample() => _live.Invalidate();

        /// <summary>Back on the window's thread, once the picture is read (the window may have closed meanwhile).</summary>
        private void Back(Action action)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // The window closed meanwhile.
            }
        }
    }
}
