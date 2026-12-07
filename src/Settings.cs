using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace AutoClicker
{
    /// <summary>Small INI-style settings file stored next to the executable.</summary>
    internal sealed class AppSettings
    {
        public int X;
        public int Y;
        public int IntervalMs;
        public int ClickCount;
        public string Button;
        public bool RestoreCursor;
        public bool TopMost;

        public static string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini"); }
        }

        public static AppSettings CreateDefault()
        {
            AppSettings s = new AppSettings();
            s.X = 0;
            s.Y = 0;
            s.IntervalMs = 100;
            s.ClickCount = 0;
            s.Button = "left";
            s.RestoreCursor = true;
            s.TopMost = false;
            return s;
        }

        public static AppSettings Load()
        {
            AppSettings s = CreateDefault();
            try
            {
                if (!File.Exists(FilePath))
                {
                    return s;
                }

                Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string raw in File.ReadAllLines(FilePath))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#") || line.StartsWith("["))
                    {
                        continue;
                    }

                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }

                    values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }

                s.X = ReadInt(values, "x", s.X);
                s.Y = ReadInt(values, "y", s.Y);
                s.IntervalMs = Math.Max(1, ReadInt(values, "interval", s.IntervalMs));
                s.ClickCount = Math.Max(0, ReadInt(values, "count", s.ClickCount));
                string button = ReadString(values, "button", s.Button);
                if (button == "right" || button == "middle" || button == "left")
                {
                    s.Button = button;
                }
                s.RestoreCursor = ReadBool(values, "restore_cursor", s.RestoreCursor);
                s.TopMost = ReadBool(values, "topmost", s.TopMost);
            }
            catch
            {
                // A broken settings file must never stop the app from starting.
            }

            return s;
        }

        public void Save()
        {
            try
            {
                string[] lines = new string[]
                {
                    "; AutoClicker settings",
                    "x=" + X.ToString(CultureInfo.InvariantCulture),
                    "y=" + Y.ToString(CultureInfo.InvariantCulture),
                    "interval=" + IntervalMs.ToString(CultureInfo.InvariantCulture),
                    "count=" + ClickCount.ToString(CultureInfo.InvariantCulture),
                    "button=" + (Button ?? "left"),
                    "restore_cursor=" + (RestoreCursor ? "1" : "0"),
                    "topmost=" + (TopMost ? "1" : "0")
                };
                File.WriteAllLines(FilePath, lines);
            }
            catch
            {
            }
        }

        private static int ReadInt(Dictionary<string, string> values, string key, int fallback)
        {
            string text;
            int parsed;
            if (values.TryGetValue(key, out text) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }
            return fallback;
        }

        private static string ReadString(Dictionary<string, string> values, string key, string fallback)
        {
            string text;
            if (values.TryGetValue(key, out text) && text.Length > 0)
            {
                return text.ToLowerInvariant();
            }
            return fallback;
        }

        private static bool ReadBool(Dictionary<string, string> values, string key, bool fallback)
        {
            string text;
            if (!values.TryGetValue(key, out text))
            {
                return fallback;
            }

            text = text.ToLowerInvariant();
            if (text == "1" || text == "true" || text == "yes" || text == "on")
            {
                return true;
            }
            if (text == "0" || text == "false" || text == "no" || text == "off")
            {
                return false;
            }
            return fallback;
        }
    }
}
