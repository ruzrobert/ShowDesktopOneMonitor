using System;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;

namespace ShowDesktopOneMonitor
{
    /// <summary>
    /// User settings, stored as JSON in
    /// %LocalAppData%\ShowDesktopOneMonitor\settings.json.
    /// A corrupt or hand-edited file falls back to defaults instead of
    /// crashing the app at startup.
    /// </summary>
    public sealed class AppSettings
    {
        public string HotkeyKey { get; set; } = nameof(Keys.D);

        public int Modifiers { get; set; } =
            (int)(KeyModifiers.Windows | KeyModifiers.Shift);

        /// <summary>
        /// True when the user picked the Win+D preset. That mode uses the
        /// low-level hook instead of RegisterHotKey, because Win+D is a
        /// reserved shell shortcut (upstream issues #1 and #18).
        /// </summary>
        public bool UseWinDOverride { get; set; }

        /// <summary>Start at user logon via the per-user Run key (upstream issue #19).</summary>
        public bool StartWithWindows { get; set; }

        /// <summary>
        /// Always run as administrator through a highest-privileges
        /// scheduled task at logon. One UAC consent creates the task;
        /// no prompt appears at later logons.
        /// </summary>
        public bool RunAsAdministrator { get; set; }

        public static AppSettings Default => new AppSettings();

        [System.Text.Json.Serialization.JsonIgnore]
        public HotkeyCombo Combo
        {
            get
            {
                if (UseWinDOverride)
                    return new HotkeyCombo(Keys.D, KeyModifiers.Windows);

                Keys key = ParseKey(HotkeyKey, out Keys parsed) ? parsed : Keys.D;
                return new HotkeyCombo(key, (KeyModifiers)Modifiers);
            }
        }

        public static bool ParseKey(string? name, out Keys key)
        {
            return Enum.TryParse(name, out key) && !IsModifierKey(key);
        }

        public static bool IsModifierKey(Keys key)
        {
            return key is Keys.ShiftKey or Keys.ControlKey or Keys.Menu
                or Keys.LWin or Keys.RWin or Keys.LShiftKey or Keys.RShiftKey
                or Keys.LControlKey or Keys.RControlKey or Keys.Shift or Keys.Control or Keys.Alt;
        }

        /// <summary>Replaces any invalid values with safe defaults. Returns true if changed.</summary>
        public bool Normalize()
        {
            bool changed = false;

            if (UseWinDOverride)
            {
                HotkeyKey = nameof(Keys.D);
                Modifiers = (int)KeyModifiers.Windows;
                return true;
            }

            if (!ParseKey(HotkeyKey, out _))
            {
                HotkeyKey = nameof(Keys.D);
                Modifiers = (int)(KeyModifiers.Windows | KeyModifiers.Shift);
                changed = true;
            }

            const int allowed =
                (int)(KeyModifiers.Alt | KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Windows);
            if ((Modifiers & ~allowed) != 0)
            {
                Modifiers = (int)(KeyModifiers.Windows | KeyModifiers.Shift);
                changed = true;
            }

            // A shortcut with no modifiers at all would fire while typing.
            // Only function keys are allowed to stand alone.
            if (Modifiers == 0 && ParseKey(HotkeyKey, out Keys key) &&
                !(key >= Keys.F1 && key <= Keys.F24))
            {
                Modifiers = (int)(KeyModifiers.Windows | KeyModifiers.Shift);
                changed = true;
            }

            return changed;
        }
    }

    public static class SettingsStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
        };

        public static string DefaultDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ShowDesktopOneMonitor");

        public static string DefaultFilePath => Path.Combine(DefaultDirectory, "settings.json");

        public static string LogFilePath => Path.Combine(DefaultDirectory, "error.log");

        public static AppSettings Load() => LoadFromFile(DefaultFilePath);

        public static AppSettings LoadFromFile(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return AppSettings.Default;

                string json = File.ReadAllText(path);
                AppSettings? settings =
                    JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (settings == null)
                    return AppSettings.Default;

                settings.Normalize();
                return settings;
            }
            catch
            {
                // Corrupt settings must never stop the tray app from starting.
                return AppSettings.Default;
            }
        }

        public static void Save(AppSettings settings)
        {
            settings.Normalize();
            SaveToFile(settings, DefaultFilePath);
        }

        public static void SaveToFile(AppSettings settings, string path)
        {
            settings.Normalize();
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            string json = JsonSerializer.Serialize(settings, JsonOptions);
            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, path, overwrite: true);
        }
    }
}
