using System;
using System.Windows.Forms;

namespace ShowDesktopOneMonitor
{
    /// <summary>
    /// Settings dialog, built in code (no designer file) so the project
    /// stays simple to build with the plain .NET SDK.
    ///
    /// Shortcut choices cover the long-standing requests in upstream
    /// issues #1, #15 and #18: a configurable shortcut, Win+D as an
    /// option, and non-Windows combos such as Alt+1 for touchpad
    /// gestures.
    /// </summary>
    public sealed class SettingsForm : Form
    {
        private readonly ComboBox _presetBox;
        private readonly Button _captureButton;
        private readonly Label _currentLabel;
        private readonly CheckBox _startupCheck;
        private readonly CheckBox _adminCheck;
        private bool _capturing;
        private Keys _customKey = Keys.D1;
        private KeyModifiers _customModifiers = KeyModifiers.Alt;

        public AppSettings? ResultSettings { get; private set; }

        public SettingsForm(AppSettings current)
        {
            Text = "Show Desktop on One Monitor - Settings";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new System.Drawing.Size(460, 364);
            KeyPreview = true;

            var title = new Label
            {
                Text = "Show or restore the desktop on the monitor where the cursor is.",
                AutoSize = false,
                Location = new System.Drawing.Point(16, 14),
                Size = new System.Drawing.Size(428, 20),
            };
            Controls.Add(title);

            var shortcutLabel = new Label
            {
                Text = "Shortcut:",
                Location = new System.Drawing.Point(16, 46),
                AutoSize = true,
            };
            Controls.Add(shortcutLabel);

            _presetBox = new ComboBox
            {
                Location = new System.Drawing.Point(16, 68),
                Size = new System.Drawing.Size(428, 24),
                DropDownStyle = ComboBoxStyle.DropDownList,
            };
            _presetBox.Items.AddRange(new object[]
            {
                "Win + Shift + D  (default)",
                "Win + D  (replaces the system shortcut on this monitor)",
                "Alt + 1",
                "Ctrl + Shift + D",
                "Custom...",
            });
            _presetBox.SelectedIndexChanged += (s, e) => RefreshCurrentLabel();
            Controls.Add(_presetBox);

            _captureButton = new Button
            {
                Text = "Set a custom shortcut...",
                Location = new System.Drawing.Point(16, 102),
                Size = new System.Drawing.Size(428, 28),
            };
            _captureButton.Click += (s, e) =>
            {
                _presetBox.SelectedIndex = 4;
                _capturing = true;
                RefreshCurrentLabel();
            };
            Controls.Add(_captureButton);

            _currentLabel = new Label
            {
                Location = new System.Drawing.Point(16, 138),
                Size = new System.Drawing.Size(428, 40),
                AutoSize = false,
            };
            Controls.Add(_currentLabel);

            _startupCheck = new CheckBox
            {
                Text = "Start with Windows (at logon, no administrator rights needed)",
                Location = new System.Drawing.Point(16, 186),
                Size = new System.Drawing.Size(428, 24),
                Checked = current.StartWithWindows,
            };
            Controls.Add(_startupCheck);

            _adminCheck = new CheckBox
            {
                Text = "Always run as administrator (scheduled task at logon, asks once)",
                Location = new System.Drawing.Point(16, 216),
                Size = new System.Drawing.Size(428, 24),
                Checked = current.RunAsAdministrator,
            };
            Controls.Add(_adminCheck);

            var note = new Label
            {
                Text = "Administrator rights are not needed for normal windows. Enable " +
                       "the option above only if you need to show the desktop on " +
                       "programs that run as administrator. The first enable asks " +
                       "once (UAC) and creates a logon task; later logons start " +
                       "elevated with no prompt. Disabling removes the task.",
                Location = new System.Drawing.Point(16, 246),
                Size = new System.Drawing.Size(428, 56),
                AutoSize = false,
            };
            Controls.Add(note);

            var saveButton = new Button
            {
                Text = "Save",
                DialogResult = DialogResult.None,
                Location = new System.Drawing.Point(268, 322),
                Size = new System.Drawing.Size(84, 30),
            };
            saveButton.Click += (s, e) =>
            {
                ResultSettings = BuildSettings(current);
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(saveButton);
            AcceptButton = saveButton;

            var cancelButton = new Button
            {
                Text = "Cancel",
                Location = new System.Drawing.Point(360, 322),
                Size = new System.Drawing.Size(84, 30),
            };
            cancelButton.Click += (s, e) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            CancelButton = cancelButton;
            Controls.Add(cancelButton);

            SelectPresetFor(current);
            RefreshCurrentLabel();
        }

        private void SelectPresetFor(AppSettings current)
        {
            if (current.UseWinDOverride)
            {
                _presetBox.SelectedIndex = 1;
                return;
            }

            HotkeyCombo combo = current.Combo;
            _presetBox.SelectedIndex = combo switch
            {
                var c when c.Key == Keys.D1 && c.Modifiers == KeyModifiers.Alt => 2,
                var c when c.Key == Keys.D &&
                    c.Modifiers == (KeyModifiers.Control | KeyModifiers.Shift) => 3,
                var c when c.Key == Keys.D &&
                    c.Modifiers == (KeyModifiers.Windows | KeyModifiers.Shift) => 0,
                _ => 4,
            };

            if (_presetBox.SelectedIndex == 4)
            {
                _customKey = combo.Key;
                _customModifiers = combo.Modifiers;
            }
        }

        private AppSettings BuildSettings(AppSettings current)
        {
            var settings = new AppSettings
            {
                StartWithWindows = _startupCheck.Checked,
                RunAsAdministrator = _adminCheck.Checked,
            };

            switch (_presetBox.SelectedIndex)
            {
                case 1:
                    settings.UseWinDOverride = true;
                    settings.HotkeyKey = nameof(Keys.D);
                    settings.Modifiers = (int)KeyModifiers.Windows;
                    break;
                case 2:
                    settings.HotkeyKey = nameof(Keys.D1);
                    settings.Modifiers = (int)KeyModifiers.Alt;
                    break;
                case 3:
                    settings.HotkeyKey = nameof(Keys.D);
                    settings.Modifiers = (int)(KeyModifiers.Control | KeyModifiers.Shift);
                    break;
                case 4:
                    settings.HotkeyKey = _customKey.ToString();
                    settings.Modifiers = (int)_customModifiers;
                    break;
                default:
                    settings.HotkeyKey = nameof(Keys.D);
                    settings.Modifiers = (int)(KeyModifiers.Windows | KeyModifiers.Shift);
                    break;
            }

            _ = current;
            return settings;
        }

        private void RefreshCurrentLabel()
        {
            if (_capturing)
            {
                _currentLabel.Text = "Press the key combination now... " +
                                     "(Esc cancels, nothing is chosen yet)";
                return;
            }

            var probe = new AppSettings
            {
                StartWithWindows = _startupCheck.Checked,
                RunAsAdministrator = _adminCheck.Checked,
            };
            switch (_presetBox.SelectedIndex)
            {
                case 1:
                    probe.UseWinDOverride = true;
                    break;
                case 2:
                    probe.HotkeyKey = nameof(Keys.D1);
                    probe.Modifiers = (int)KeyModifiers.Alt;
                    break;
                case 3:
                    probe.HotkeyKey = nameof(Keys.D);
                    probe.Modifiers = (int)(KeyModifiers.Control | KeyModifiers.Shift);
                    break;
                case 4:
                    probe.HotkeyKey = _customKey.ToString();
                    probe.Modifiers = (int)_customModifiers;
                    break;
                default:
                    probe.HotkeyKey = nameof(Keys.D);
                    probe.Modifiers = (int)(KeyModifiers.Windows | KeyModifiers.Shift);
                    break;
            }

            _currentLabel.Text =
                $"Current shortcut: {probe.Combo.Display}\n" +
                "If another app already uses it, the tray icon will warn you at startup.";
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_capturing)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    _capturing = false;
                    RefreshCurrentLabel();
                    return;
                }

                if (AppSettings.IsModifierKey(e.KeyCode) ||
                    e.KeyCode is Keys.LWin or Keys.RWin)
                {
                    return;
                }

                KeyModifiers modifiers = (KeyModifiers)0;
                if (e.Control) modifiers |= KeyModifiers.Control;
                if (e.Alt) modifiers |= KeyModifiers.Alt;
                if (e.Shift) modifiers |= KeyModifiers.Shift;
                // Windows-key combinations cannot be captured reliably in
                // a form (the shell owns them before the form sees them).
                // Win+D is offered as a preset instead.
                if (e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin)
                    return;

                bool isFunctionKey = e.KeyCode >= Keys.F1 && e.KeyCode <= Keys.F24;
                if (modifiers == (KeyModifiers)0 && !isFunctionKey)
                {
                    // A bare letter would fire while typing, and the
                    // settings loader would silently replace it. Say so
                    // here instead and keep waiting for a combination.
                    _currentLabel.Text =
                        "That key needs a modifier. Press Ctrl, Alt, or Shift " +
                        "plus a key (a bare F-key is allowed), or Esc to cancel.";
                    return;
                }

                _customModifiers = modifiers;
                _customKey = e.KeyCode;
                _capturing = false;
                RefreshCurrentLabel();
                return;
            }

            base.OnKeyDown(e);
        }
    }
}
