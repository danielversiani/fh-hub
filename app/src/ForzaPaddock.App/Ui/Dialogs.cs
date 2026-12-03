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
