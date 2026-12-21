using System.Drawing;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>Small questions in the app's look: a name to type, or a yes or no.</summary>
    internal static class Dialogs
    {
        /// <summary>Asks for a text (a preset's name); null when cancelled.</summary>
        public static string? Ask(IWin32Window owner, string title, string question, string initial = "")
        {
            using (var form = Frame(title, out var stack))
            {
                stack.Add(new TextBlock(question, Theme.Body(9.75f), Theme.Muted));
                var field = stack.Add(new Field(initial));
                Buttons(stack, form, T.Get("ok"), PillKind.Primary);
                form.Shown += (s, e) =>
                {
                    field.Box.Focus();
                    field.Box.SelectAll();
                };
                field.Box.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Enter) form.DialogResult = DialogResult.OK;
                    if (e.KeyCode == Keys.Escape) form.DialogResult = DialogResult.Cancel;
                };
                Fit(form, stack);
                return form.ShowDialog(owner) == DialogResult.OK ? field.Box.Text : null;
            }
        }

        /// <summary>Asks a yes or no; true for yes.</summary>
        public static bool Confirm(IWin32Window owner, string title, string question, string yes, bool danger = false)
        {
            using (var form = Frame(title, out var stack))
            {
                stack.Add(new TextBlock(question, Theme.Body(9.75f), Theme.Text));
                Buttons(stack, form, yes, danger ? PillKind.Danger : PillKind.Primary);
                Fit(form, stack);
                return form.ShowDialog(owner) == DialogResult.OK;
            }
        }

        /// <summary>Tells something, with one button to close.</summary>
        public static void Tell(IWin32Window? owner, string title, string text)
        {
            // The window that asked may have closed while a lap was being sent.
            if (owner is Control control && control.IsDisposed) owner = null;
            using (var form = Frame(title, out var stack))
            {
                stack.Add(new TextBlock(text, Theme.Body(9.75f), Theme.Text));
                var row = stack.Add(new Row());
                row.Spring();
                row.Add(new PillButton(T.Get("ok"), PillKind.Primary, null, (s, e) => form.DialogResult = DialogResult.OK));
                Fit(form, stack);
                form.ShowDialog(owner);
            }
        }

        /// <summary>A long text to read and copy (a licence), in a window that can be resized.</summary>
        public static void ShowText(IWin32Window? owner, string title, string text)
        {
            using (var form = TextWindow(title, text)) form.ShowDialog(owner);
        }

        /// <summary>The window of <see cref="ShowText"/>, not shown yet (--preview photographs it).</summary>
        internal static Form TextWindow(string title, string text)
        {
            var form = new Form
            {
                Text = title,
                FormBorderStyle = FormBorderStyle.Sizable,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                ShowInTaskbar = false,
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Font = Theme.Body(),
                AutoScaleMode = AutoScaleMode.None,
                ClientSize = new Size(Theme.S(760), Theme.S(600)),
                MinimumSize = new Size(Theme.S(420), Theme.S(320)),
                KeyPreview = true,
            };
            form.HandleCreated += (s, e) => Theme.DarkTitleBar(form);
            form.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) form.DialogResult = DialogResult.Cancel;
            };
            var box = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                WordWrap = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Well,
                ForeColor = Theme.Text,
                Font = Theme.Body(9.5f),
                Dock = DockStyle.Fill,
                // A TextBox breaks lines only on CR LF.
                Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n"),
            };
            Theme.DarkScroll(box);
            // One panel holds everything, so a picture of the first control shows the whole window.
            var root = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
            var frame = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Well, Padding = new Padding(Theme.S(16), Theme.S(12), Theme.S(4), Theme.S(12)) };
            frame.Controls.Add(box);
            var bar = new Stack { BackColor = Theme.Surface, Padding = new Padding(Theme.S(16), Theme.S(12), Theme.S(16), Theme.S(14)), Dock = DockStyle.Bottom };
            var row = bar.Add(new Row());
            row.Spring();
            row.Add(new PillButton(T.Get("ok"), PillKind.Primary, null, (s, e) => form.DialogResult = DialogResult.OK));
            bar.Height = bar.HeightFor(form.ClientSize.Width);
            // The text fills what the bar leaves: the fill control goes in first.
            root.Controls.Add(frame);
            root.Controls.Add(bar);
            form.Controls.Add(root);
            // Nothing selected when it opens, and the text starts at the top.
            form.Shown += (s, e) =>
            {
                box.SelectionStart = 0;
                box.SelectionLength = 0;
                box.ScrollToCaret();
            };
            return form;
        }

        internal static Form Frame(string title, out Stack stack)
        {
            var form = new Form
            {
                Text = title,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false,
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Font = Theme.Body(),
                AutoScaleMode = AutoScaleMode.None,
                ClientSize = new Size(Theme.S(400), Theme.S(160)),
                KeyPreview = true,
            };
            form.HandleCreated += (s, e) => Theme.DarkTitleBar(form);
            form.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) form.DialogResult = DialogResult.Cancel;
            };
            stack = new Stack { BackColor = Theme.Surface, Padding = new Padding(Theme.S(20)), Gap = Theme.S(14), Dock = DockStyle.Fill };
            form.Controls.Add(stack);
            return form;
        }

        /// <summary>Cancel and the button that says yes, which comes back.</summary>
        internal static PillButton Buttons(Stack stack, Form form, string yes, PillKind kind)
        {
            var row = stack.Add(new Row());
            row.Spring();
            row.Add(new PillButton(T.Get("cancel"), PillKind.Ghost, null, (s, e) => form.DialogResult = DialogResult.Cancel));
            return row.Add(new PillButton(yes, kind, null, (s, e) => form.DialogResult = DialogResult.OK));
        }

        internal static void Fit(Form form, Stack stack)
        {
            form.ClientSize = new Size(form.ClientSize.Width, stack.HeightFor(form.ClientSize.Width));
        }
    }
}
