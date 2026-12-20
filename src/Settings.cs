using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MoletteYTMusic
{
    sealed class Settings
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunValue = "MoletteYTMusic";

        static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MoletteYTMusic");

        readonly string path = Path.Combine(Folder, "settings.ini");

        public int StepPercent = 5;
        public bool ShowOverlay = true;
        public bool FirstRun;

        public static Settings Load()
        {
            var settings = new Settings();
            if (!File.Exists(settings.path))
            {
                settings.FirstRun = true;
                return settings;
            }

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in File.ReadAllLines(settings.path))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }

            string value;
            int step;
            if (values.TryGetValue("pas", out value) && int.TryParse(value, out step) && step >= 1 && step <= 25)
                settings.StepPercent = step;
            if (values.TryGetValue("indicateur", out value))
                settings.ShowOverlay = value != "0";
            return settings;
        }

        public void Save()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllLines(path, new[]
            {
                "pas=" + StepPercent,
                "indicateur=" + (ShowOverlay ? "1" : "0"),
            });
        }

        public static bool StartWithWindows
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && key.GetValue(RunValue) != null;
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue(RunValue, "\"" + Application.ExecutablePath + "\"");
                    else key.DeleteValue(RunValue, false);
                }
            }
        }
    }
}
