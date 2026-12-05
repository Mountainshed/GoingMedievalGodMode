using System;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using BepInEx.Logging;

namespace GoingMedievalGodMode.Core
{
    /// <summary>
    /// Persistent log that survives game restarts (BepInEx overwrites LogOutput.log on every launch).
    /// One file per session under BepInEx\logs\GoingMedievalGodMode\, keeping the most recent sessions.
    /// Captures every message from this mod plus errors/fatals from any source (game exceptions included).
    /// </summary>
    internal sealed class SessionLog : ILogListener
    {
        private const int KeepSessions = 15;

        private readonly string sourceName;
        private readonly StreamWriter writer;
        private readonly object gate = new object();

        private SessionLog(string sourceName, string path)
        {
            this.sourceName = sourceName;
            // UTF-8 *with* BOM so Notepad / Windows PowerShell detect the encoding (× and — otherwise show as mojibake).
            writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read), new UTF8Encoding(true))
            {
                AutoFlush = true
            };
            FilePath = path;
        }

        public string FilePath { get; }

        public static SessionLog Start(string sourceName, string version)
        {
            try
            {
                var dir = Path.Combine(Paths.BepInExRootPath, "logs", "GoingMedievalGodMode");
                Directory.CreateDirectory(dir);
                Prune(dir);

                var path = Path.Combine(dir, $"GodMode-{DateTime.Now:yyyyMMdd-HHmmss}.log");
                var log = new SessionLog(sourceName, path);
                log.Write($"=== {sourceName} {version} session started {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===");
                log.Write($"Game: {Paths.ProcessName}, Unity {UnityEngine.Application.unityVersion}, game version {UnityEngine.Application.version}");
                BepInEx.Logging.Logger.Listeners.Add(log);
                return log;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"[SessionLog] Could not start persistent log: {e.Message}");
                return null;
            }
        }

        public void LogEvent(object sender, LogEventArgs eventArgs)
        {
            var fromUs = eventArgs.Source?.SourceName == sourceName;
            var severe = (eventArgs.Level & (LogLevel.Error | LogLevel.Fatal)) != 0;
            if (!fromUs && !severe)
            {
                return;
            }
            Write($"[{eventArgs.Level,-7}:{eventArgs.Source?.SourceName}] {eventArgs.Data}");
        }

        private void Write(string line)
        {
            lock (gate)
            {
                try
                {
                    writer.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {line}");
                }
                catch
                {
                    // Never let logging failures affect the game.
                }
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                try
                {
                    writer.WriteLine($"{DateTime.Now:HH:mm:ss.fff} === session ended ===");
                    writer.Dispose();
                }
                catch
                {
                    // ignored
                }
            }
        }

        private static void Prune(string dir)
        {
            var old = new DirectoryInfo(dir).GetFiles("GodMode-*.log")
                .OrderByDescending(f => f.Name)
                .Skip(KeepSessions - 1);
            foreach (var file in old)
            {
                try
                {
                    file.Delete();
                }
                catch
                {
                    // File may be open by an editor; try again next session.
                }
            }
        }
    }
}
