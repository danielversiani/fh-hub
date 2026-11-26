using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App
{
    /// <summary>The app's own window: telemetry port, presets, and the options to start by itself.</summary>
    internal sealed class MainForm : Form
    {
        private static readonly Color Bg = Color.FromArgb(0x14, 0x16, 0x18);
        private static readonly Color Panel = Color.FromArgb(0x1d, 0x20, 0x23);
        private static readonly Color Fg = Color.FromArgb(0xe8, 0xea, 0xec);
        private static readonly Color MutedFg = Color.FromArgb(0x9a, 0xa1, 0xa9);

        private readonly AppSettings _settings;
        private readonly TelemetryHub _hub;
        private readonly LapStore _lapStore = new LapStore(Paths.Laps);
        private AnalysisForm? _analysis;
        private readonly OverlayManager _overlay;
        private readonly bool _startHidden;
        private readonly bool _preview;
        private readonly Timer _statusTimer = new Timer { Interval = 500 };
        private readonly NotifyIcon _tray;
        private List<Preset> _presets;

        private readonly Label _status = new Label();
        private readonly Label _carLine = new Label();
        private readonly NumericUpDown _listen = new NumericUpDown();
        private readonly NumericUpDown _relay = new NumericUpDown();
        private readonly ComboBox _presetBox = new ComboBox();
        private readonly Button _load = new Button();
        private readonly Button _edit = new Button();
        private readonly Button _save = new Button();
        private readonly Button _new = new Button();
        private readonly Button _delete = new Button();
        private readonly Button _demo = new Button();
        private readonly CheckedListBox _kinds = new CheckedListBox();
        private readonly Label _editHelp = new Label();
        private readonly CheckBox _autostart = new CheckBox();
        private readonly CheckBox _autoload = new CheckBox();
        private readonly CheckBox _onlyGame = new CheckBox();
        private bool _syncing;

        /// <summary>Screen scale (1 at 100%): sizes below are written for 100% and multiplied.</summary>
        private static float K = 1f;

        private static int S(int px) => (int)Math.Round(px * K);

        /// <param name="preview">Only drawn to a picture (--preview): no port, no tray icon, no saving.</param>
        public MainForm(bool startHidden, bool preview = false)
        {
            _startHidden = startHidden;
            _preview = preview;
            // The DPI fonts are drawn at, which is what the layout has to follow.
            using (var screen = Graphics.FromHwnd(IntPtr.Zero)) K = screen.DpiX / 96f;
            _settings = AppSettings.Load();
            _hub = new TelemetryHub(new FileReferenceStore(), _lapStore);
            _overlay = new OverlayManager(_hub, new GameWindow()) { OnlyWithGameInFront = _settings.OnlyWithGameInFront };
            _overlay.Moved += (s, e) => _save.Enabled = true;
            _presets = PresetStore.LoadAll();

            Text = "Forza Paddock";
            Icon = LoadIcon();
            BackColor = Bg;
            ForeColor = Fg;
            Font = new Font("Segoe UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(560), S(660));
            StartPosition = FormStartPosition.CenterScreen;

            _tray = new NotifyIcon { Icon = Icon, Text = "Forza Paddock", Visible = !preview };
            var menu = new ContextMenuStrip();
            menu.Items.Add(T.Get("tray.open"), null, (s, e) => ShowFromTray());
            menu.Items.Add(T.Get("button.load"), null, (s, e) => ToggleLoaded());
            menu.Items.Add(T.Get("tray.exit"), null, (s, e) => Close());
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += (s, e) => ShowFromTray();

            BuildLayout();
            FillPresets(_settings.PresetName);
            RefreshStatus();
            if (preview) return;
            _hub.Start(_settings.ListenPort, _settings.RelayPort);
            if (_settings.LoadPresetOnStart) SetLoaded(true);

            _statusTimer.Tick += (s, e) => RefreshStatus();
            _statusTimer.Start();
            RefreshStatus();
        }

        protected override void SetVisibleCore(bool value)
        {
            // Started with Windows: stay in the tray until the player opens the window.
            if (_startHidden && !IsHandleCreated)
            {
                CreateHandle();
                value = false;
            }
            base.SetVisibleCore(value);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized) Hide();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _statusTimer.Dispose();
            _overlay.Dispose();
            _hub.Dispose();
            _tray.Visible = false;
            _tray.Dispose();
            base.OnFormClosed(e);
        }

        private void ShowFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void BuildLayout()
        {
            var root = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(S(16), S(12), S(16), S(12)),
            };
            Controls.Add(root);

            var title = new Label { Text = "FORZA PADDOCK", AutoSize = true, ForeColor = BoxPainter.Accent, Font = new Font("Segoe UI", 15f, FontStyle.Bold) };
            var subtitle = new Label { Text = T.Get("app.subtitle"), AutoSize = true, ForeColor = MutedFg, Margin = new Padding(S(3), 0, S(3), S(10)) };
            root.Controls.Add(title);
            root.Controls.Add(subtitle);

            _status.AutoSize = true;
            _status.MaximumSize = new Size(S(510), 0);
            _status.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            _carLine.AutoSize = true;
            _carLine.ForeColor = MutedFg;
            _carLine.Margin = new Padding(S(3), S(2), S(3), S(10));
            root.Controls.Add(_status);
            root.Controls.Add(_carLine);

            // Telemetry.
            root.Controls.Add(Heading(T.Get("group.telemetry")));
            var ports = Row();
            Setup(_listen, _settings.ListenPort);
            Setup(_relay, _settings.RelayPort);
            ports.Controls.Add(Caption(T.Get("label.listen")));
            ports.Controls.Add(_listen);
            ports.Controls.Add(Caption(T.Get("label.relay")));
            ports.Controls.Add(_relay);
            var apply = MakeButton(T.Get("button.apply"), (s, e) => ApplyPorts());
            ports.Controls.Add(apply);
            root.Controls.Add(ports);
            root.Controls.Add(Help(T.Get("help.dataOut")));

            // Boxes.
            root.Controls.Add(Heading(T.Get("group.boxes")));
            var presetRow = Row();
            presetRow.Controls.Add(Caption(T.Get("label.preset")));
            _presetBox.DropDownStyle = ComboBoxStyle.DropDownList;
            _presetBox.Width = S(170);
            _presetBox.SelectedIndexChanged += (s, e) => PresetChosen();
            presetRow.Controls.Add(_presetBox);
            Style(_load, T.Get("button.load"), (s, e) => ToggleLoaded());
            presetRow.Controls.Add(_load);
            root.Controls.Add(presetRow);

            var editRow = Row();
            Style(_edit, T.Get("button.edit"), (s, e) => ToggleEditing());
            Style(_save, T.Get("button.save"), (s, e) => SavePreset());
            Style(_new, T.Get("button.new"), (s, e) => NewPreset());
            Style(_delete, T.Get("button.delete"), (s, e) => DeletePreset());
            _save.Enabled = false;
            editRow.Controls.AddRange(new Control[] { _edit, _save, _new, _delete });
            root.Controls.Add(editRow);

            _kinds.CheckOnClick = true;
            _kinds.BackColor = Panel;
            _kinds.ForeColor = Fg;
            _kinds.BorderStyle = BorderStyle.None;
            _kinds.Width = S(300);
            _kinds.Height = S(100);
            foreach (BoxKind k in Enum.GetValues(typeof(BoxKind))) _kinds.Items.Add(new KindItem(k));
            _kinds.ItemCheck += (s, e) => KindChecked(e);
            var kindsLabel = Caption(T.Get("label.inPreset"));
            _editHelp.Text = T.Get("help.edit");
            StyleHelp(_editHelp);
            var editPanel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Name = "edit" };
            editPanel.Controls.Add(kindsLabel);
            editPanel.Controls.Add(_kinds);
            editPanel.Controls.Add(_editHelp);
            editPanel.Visible = false;
            root.Controls.Add(editPanel);

            Check(_autostart, T.Get("check.autostart"), Autostart.Enabled, () => Autostart.Enabled = _autostart.Checked);
            Check(_autoload, T.Get("check.autoload"), _settings.LoadPresetOnStart, () =>
            {
                _settings.LoadPresetOnStart = _autoload.Checked;
                _settings.Save();
            });
            Check(_onlyGame, T.Get("check.onlyGame"), _settings.OnlyWithGameInFront, () =>
            {
                _settings.OnlyWithGameInFront = _onlyGame.Checked;
                _overlay.OnlyWithGameInFront = _onlyGame.Checked;
                _settings.Save();
            });
            root.Controls.Add(_autostart);
            root.Controls.Add(_autoload);
            root.Controls.Add(_onlyGame);

            Style(_demo, T.Get("button.demo"), (s, e) => ToggleDemo());
            var analysis = MakeButton(T.Get("button.analysis"), (s, e) => OpenAnalysis());
            var tools = Row();
            tools.Margin = new Padding(0, S(12), 0, S(6));
            tools.Controls.Add(analysis);
            tools.Controls.Add(_demo);
            root.Controls.Add(tools);

            var folder = new LinkLabel { Text = T.Get("link.folder"), AutoSize = true, LinkColor = BoxPainter.Accent, Margin = new Padding(S(3), S(6), S(3), S(3)) };
            folder.LinkClicked += (s, e) =>
            {
                Directory.CreateDirectory(Paths.Root);
                Process.Start("explorer.exe", "\"" + Paths.Root + "\"");
            };
            root.Controls.Add(folder);
            root.Controls.Add(new Label
            {
                Text = "v" + Application.ProductVersion + " · forzapaddock.racing",
                AutoSize = true,
                ForeColor = MutedFg,
                Margin = new Padding(S(3), S(8), S(3), S(3)),
            });
        }

        private void RefreshStatus()
        {
            var f = _hub.Snapshot();
            if (_hub.Error != null)
            {
                _status.Text = _hub.Error;
                _status.ForeColor = Color.FromArgb(0xff, 0x5a, 0x5a);
            }
            else if (_hub.DemoOn)
            {
                _status.Text = "● " + T.Get("status.demo");
                _status.ForeColor = BoxPainter.Accent;
            }
            else if (f.Fresh)
            {
                _status.Text = "● " + (f.Driving ? T.Format("status.receiving", f.PacketsPerSecond) : T.Get("status.menu"));
                _status.ForeColor = Color.FromArgb(0x3d, 0xdc, 0x84);
            }
            else
            {
                _status.Text = "○ " + T.Format("status.waiting", _settings.ListenPort);
                _status.ForeColor = MutedFg;
            }
            var p = f.Packet;
            _carLine.Text = p != null && p.HasCar
                ? T.Format("status.car", p.CarOrdinal, Packet.ClassName(p.CarClass), p.CarPerformanceIndex, Packet.DrivetrainName(p.DrivetrainType))
                : " ";
        }

        private void ApplyPorts()
        {
            _settings.ListenPort = (int)_listen.Value;
            _settings.RelayPort = (int)_relay.Value;
            _settings.Save();
            _hub.Start(_settings.ListenPort, _settings.RelayPort);
            RefreshStatus();
        }

        private void FillPresets(string select)
        {
            _syncing = true;
            _presetBox.Items.Clear();
            foreach (var p in _presets) _presetBox.Items.Add(p.Name);
            var index = _presets.FindIndex(p => p.Name == select);
            _presetBox.SelectedIndex = index >= 0 ? index : 0;
            _syncing = false;
            PresetChosen();
        }

        private Preset Current => _presets[Math.Max(0, _presetBox.SelectedIndex)];

        private void PresetChosen()
        {
            if (_syncing) return;
            if (_preview) return;
            _overlay.Preset = Current;
            _settings.PresetName = Current.Name;
            _settings.Save();
            SyncKinds();
            _save.Enabled = false;
            _delete.Enabled = _presets.Count > 1;
        }

        private void SyncKinds()
        {
            _syncing = true;
            for (var i = 0; i < _kinds.Items.Count; i++)
                _kinds.SetItemChecked(i, Current.Find(((KindItem)_kinds.Items[i]).Kind) != null);
            _syncing = false;
        }

        private void KindChecked(ItemCheckEventArgs e)
        {
            if (_syncing) return;
            var kind = ((KindItem)_kinds.Items[e.Index]).Kind;
            _overlay.SetBox(kind, e.NewValue == CheckState.Checked);
            _save.Enabled = true;
        }

        private void ToggleLoaded() => SetLoaded(!_overlay.Loaded);

        private void SetLoaded(bool loaded)
        {
            _overlay.Loaded = loaded;
            _load.Text = loaded ? T.Get("button.unload") : T.Get("button.load");
            if (_tray.ContextMenuStrip != null) _tray.ContextMenuStrip.Items[1].Text = _load.Text;
        }

        private void ToggleEditing()
        {
            var editing = !_overlay.Editing;
            _overlay.Editing = editing;
            _edit.Text = editing ? T.Get("button.editDone") : T.Get("button.edit");
            Controls.Find("edit", true).First().Visible = editing;
        }

        private void SavePreset()
        {
            PresetStore.Save(Current);
            _save.Enabled = false;
        }

        private void NewPreset()
        {
            var name = Prompt(T.Get("prompt.newPreset"));
            if (string.IsNullOrWhiteSpace(name)) return;
            name = name!.Trim();
            var copy = Json.Read<Preset>(Json.Write(Current)) ?? Preset.Default(name);
            copy.Name = name;
            _presets.RemoveAll(p => p.Name == name);
            _presets.Add(copy);
            PresetStore.Save(copy);
            FillPresets(name);
        }

        private void DeletePreset()
        {
            if (_presets.Count <= 1) return;
            var preset = Current;
            if (MessageBox.Show(this, T.Format("prompt.delete", preset.Name), "Forza Paddock", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            PresetStore.Delete(preset);
            _presets.Remove(preset);
            FillPresets(_presets[0].Name);
        }

        private void OpenAnalysis()
        {
            if (_analysis == null || _analysis.IsDisposed)
            {
                _analysis = new AnalysisForm(_lapStore) { Icon = Icon };
                _analysis.Show();
            }
            else
            {
                _analysis.WindowState = FormWindowState.Normal;
                _analysis.Activate();
            }
        }

        private void ToggleDemo()
        {
            _hub.SetDemo(!_hub.DemoOn);
            _demo.Text = _hub.DemoOn ? T.Get("button.demoStop") : T.Get("button.demo");
            RefreshStatus();
        }

        private string? Prompt(string question)
        {
            using (var dialog = new Form
            {
                Text = "Forza Paddock",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(S(320), S(110)),
                MinimizeBox = false,
                MaximizeBox = false,
                BackColor = Bg,
                ForeColor = Fg,
                Font = Font,
            })
            {
                var label = new Label { Text = question, Left = S(12), Top = S(12), AutoSize = true };
                var box = new TextBox { Left = S(12), Top = S(36), Width = S(296) };
                var ok = new Button { Text = T.Get("ok"), DialogResult = DialogResult.OK, Left = S(152), Top = S(72), Width = S(75) };
                var cancel = new Button { Text = T.Get("cancel"), DialogResult = DialogResult.Cancel, Left = S(233), Top = S(72), Width = S(75) };
                dialog.Controls.AddRange(new Control[] { label, box, ok, cancel });
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                return dialog.ShowDialog(this) == DialogResult.OK ? box.Text : null;
            }
        }

        private static Icon LoadIcon()
        {
            using (var s = typeof(MainForm).Assembly.GetManifestResourceStream("ForzaPaddock.icon.ico"))
                return s != null ? new Icon(s) : SystemIcons.Application;
        }

        private static FlowLayoutPanel Row() => new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(S(520), 0), Margin = new Padding(0, S(2), 0, S(2)) };

        private static Label Heading(string text) => new Label
        {
            Text = text.ToUpperInvariant(),
            AutoSize = true,
            ForeColor = MutedFg,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Margin = new Padding(S(3), S(12), S(3), S(4)),
        };

        private static Label Caption(string text) => new Label { Text = text, AutoSize = true, Margin = new Padding(S(3), S(7), S(3), S(3)) };

        private static Label Help(string text)
        {
            var l = new Label { Text = text };
            StyleHelp(l);
            return l;
        }

        private static void StyleHelp(Label l)
        {
            l.AutoSize = true;
            l.MaximumSize = new Size(S(510), 0);
            l.ForeColor = MutedFg;
            l.Margin = new Padding(S(3), S(2), S(3), S(6));
        }

        private static void Setup(NumericUpDown n, int value)
        {
            n.Minimum = 0;
            n.Maximum = 65535;
            n.Value = Math.Max(0, Math.Min(65535, value));
            n.Width = S(72);
            n.BackColor = Panel;
            n.ForeColor = Fg;
        }

        private static Button MakeButton(string text, EventHandler click)
        {
            var b = new Button();
            Style(b, text, click);
            return b;
        }

        private static void Style(Button b, string text, EventHandler click)
        {
            b.Text = text;
            b.AutoSize = true;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Color.FromArgb(0x3a, 0x3f, 0x44);
            b.BackColor = Panel;
            b.ForeColor = Fg;
            b.Padding = new Padding(S(6), S(2), S(6), S(2));
            b.Click += click;
        }

        private static void Check(CheckBox c, string text, bool value, Action changed)
        {
            c.Text = text;
            c.AutoSize = true;
            c.Checked = value;
            c.CheckedChanged += (s, e) => changed();
        }

        private sealed class KindItem
        {
            public readonly BoxKind Kind;

            public KindItem(BoxKind kind)
            {
                Kind = kind;
            }

            public override string ToString() => T.Get("box." + Kind);
        }
    }
}
