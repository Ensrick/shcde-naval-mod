using BepInEx.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ByzantineNaval
{
    /// <summary>
    /// Every hook install and every ship decision goes to two places: the BepInEx log and a
    /// dedicated text file next to the plugin (ByzantineNaval.log, truncated at each game start), so
    /// the author can read one file after a test. Thread-safe; the simulation thread and the Unity
    /// thread both write. Lines carry the game tick when one is known.
    /// </summary>
    internal static class NavalLog
    {
        private static readonly object gate = new object();
        private static readonly HashSet<string> once = new HashSet<string>(StringComparer.Ordinal);
        private static ManualLogSource bepinex;
        private static StreamWriter file;
        private static volatile int tick;

        internal static string FilePath { get; private set; }

        /// <summary>The last game tick seen by the tick handler; 0 outside a running map.</summary>
        internal static int Tick { get => tick; set => tick = value; }

        internal static void Init(ManualLogSource logSource, string path)
        {
            lock (gate)
            {
                bepinex = logSource ?? throw new ArgumentNullException(nameof(logSource));
                FilePath = path;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    file = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read), new UTF8Encoding(false))
                    {
                        AutoFlush = true
                    };
                }
                catch (Exception ex)
                {
                    file = null;
                    bepinex.LogWarning("Naval log file could not be opened; the BepInEx log alone is used. " + ex.Message);
                }
            }
            Info("log opened: " + path);
        }

        internal static void Info(string message) => Write("INFO", message, LogLevel.Info);
        internal static void Warn(string message) => Write("WARN", message, LogLevel.Warning);
        internal static void Error(string message) => Write("ERROR", message, LogLevel.Error);

        /// <summary>Log a message once per key for the whole process.</summary>
        internal static void Once(string key, string message, bool warning = false)
        {
            lock (gate) { if (!once.Add(key)) return; }
            if (warning) Warn(message); else Info(message);
        }

        private static void Write(string level, string message, LogLevel bepinexLevel)
        {
            string line = string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff} t{1} {2} {3}",
                DateTime.Now, tick, level, message);
            lock (gate)
            {
                try { file?.WriteLine(line); }
                catch (Exception) { /* the BepInEx line below still carries the message */ }
                bepinex?.Log(bepinexLevel, "[NAVAL] " + message);
            }
        }
    }
}
