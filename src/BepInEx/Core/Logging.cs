// Adapted from BepInEx (Copyright the BepInEx contributors); LGPL-2.1, see src/BepInEx/LICENSE.
// BepInEx 6's logging (stand-in, see Core.cs): a plugin's ManualLogSource writes to Works' log, "<source>: <text>".
using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Logging;

namespace BepInEx.Logging
{
    [Flags]
    public enum LogLevel { None = 0, Fatal = 1, Error = 2, Warning = 4, Message = 8, Info = 16, Debug = 32, All = Fatal | Error | Warning | Message | Info | Debug }

    public sealed class LogEventArgs : EventArgs
    {
        public LogEventArgs(object data, LogLevel level, ILogSource source) { Data = data; Level = level; Source = source; }
        public object Data { get; private set; }
        public LogLevel Level { get; private set; }
        public ILogSource Source { get; private set; }
        public override string ToString() { return "[" + Level + ":" + (Source == null ? "" : Source.SourceName) + "] " + Data; }
    }

    public interface ILogSource : IDisposable
    {
        string SourceName { get; }
        event EventHandler<LogEventArgs> LogEvent;
    }

    public interface ILogListener : IDisposable
    {
        LogLevel LogLevelFilter { get; }
        void LogEvent(object sender, LogEventArgs eventArgs);
    }

    public class ManualLogSource : ILogSource
    {
        public ManualLogSource(string sourceName) { SourceName = sourceName; }
        public string SourceName { get; private set; }
        public event EventHandler<LogEventArgs> LogEvent;

        public void Log(LogLevel level, object data)
        {
            var args = new LogEventArgs(data, level, this);
            Logger.Write(level, SourceName, data, this, args);
            var e = LogEvent;
            if (e != null) try { e(this, args); } catch { }
        }
        public void Log(LogLevel level, BepInEx.Core.Logging.Interpolation.BepInExLogInterpolatedStringHandler logHandler) { if (logHandler.Enabled) Log(level, logHandler.ToString()); }
        public void LogFatal(object data) { Log(LogLevel.Fatal, data); }
        public void LogError(object data) { Log(LogLevel.Error, data); }
        public void LogWarning(object data) { Log(LogLevel.Warning, data); }
        public void LogMessage(object data) { Log(LogLevel.Message, data); }
        public void LogInfo(object data) { Log(LogLevel.Info, data); }
        public void LogDebug(object data) { Log(LogLevel.Debug, data); }
        public void LogFatal(BepInEx.Core.Logging.Interpolation.BepInExFatalLogInterpolatedStringHandler logHandler) { Log(LogLevel.Fatal, logHandler); }
        public void LogError(BepInEx.Core.Logging.Interpolation.BepInExErrorLogInterpolatedStringHandler logHandler) { Log(LogLevel.Error, logHandler); }
        public void LogWarning(BepInEx.Core.Logging.Interpolation.BepInExWarningLogInterpolatedStringHandler logHandler) { Log(LogLevel.Warning, logHandler); }
        public void LogMessage(BepInEx.Core.Logging.Interpolation.BepInExMessageLogInterpolatedStringHandler logHandler) { Log(LogLevel.Message, logHandler); }
        public void LogInfo(BepInEx.Core.Logging.Interpolation.BepInExInfoLogInterpolatedStringHandler logHandler) { Log(LogLevel.Info, logHandler); }
        public void LogDebug(BepInEx.Core.Logging.Interpolation.BepInExDebugLogInterpolatedStringHandler logHandler) { Log(LogLevel.Debug, logHandler); }
        public void Dispose() { lock (Logger.sources) Logger.sources.Remove(this); }
    }

    public static class Logger
    {
        internal static readonly List<ILogSource> sources = new List<ILogSource>();
        static readonly List<ILogListener> listeners = new List<ILogListener>();
        public static ICollection<ILogSource> Sources { get { return sources; } }
        public static ICollection<ILogListener> Listeners { get { return listeners; } }
        public static LogLevel ListenedLogLevels { get { return LogLevel.All; } }

        public static ManualLogSource CreateLogSource(string sourceName)
        {
            var s = new ManualLogSource(sourceName);
            lock (sources) sources.Add(s);
            return s;
        }

        // Works' level for a BepInEx one.
        internal static UnderRailWorks.LogLevel Works(LogLevel level)
        {
            if ((level & (LogLevel.Fatal | LogLevel.Error)) != 0) return UnderRailWorks.LogLevel.Error;
            if ((level & LogLevel.Warning) != 0) return UnderRailWorks.LogLevel.Warn;
            if ((level & (LogLevel.Message | LogLevel.Info)) != 0) return UnderRailWorks.LogLevel.Info;
            return UnderRailWorks.LogLevel.Debug;
        }
        internal static bool Enabled(LogLevel level) { return UnderRailWorks.WorksLog.IsWritten(Works(level)); }
        // To Works' log (at its level), and to every listener whose filter takes the level, as BepInEx passes them: the
        // source as sender and in the event's Source (null for the stand-in's own lines, which have no source).
        internal static void Write(LogLevel level, string source, object data, ILogSource from = null, LogEventArgs args = null)
        {
            if (Enabled(level)) UnderRailWorks.WorksLog.Write(Works(level), "bepinex: " + source, data == null ? "null" : data.ToString());
            ILogListener[] ls; lock (listeners) ls = listeners.ToArray();
            if (ls.Length == 0) return;
            args = args ?? new LogEventArgs(data, level, from);
            foreach (var l in ls) try { if ((l.LogLevelFilter & level) != 0) l.LogEvent(from, args); } catch { }
        }
    }
}

namespace BepInEx.Core.Logging.Interpolation
{
    // What C# builds for Log.LogInfo($"..."): the text is only made when the level is written.
    public class BepInExLogInterpolatedStringHandler
    {
        readonly StringBuilder sb;
        public BepInExLogInterpolatedStringHandler(int literalLength, int formattedCount, LogLevel logLevel, out bool isEnabled)
        {
            Enabled = BepInEx.Logging.Logger.Enabled(logLevel);
            isEnabled = Enabled;
            sb = Enabled ? new StringBuilder(literalLength + formattedCount * 8) : null;
        }
        public bool Enabled { get; private set; }
        public void AppendLiteral(string s) { if (Enabled) sb.Append(s); }
        public void AppendFormatted<T>(T t) { if (Enabled) sb.Append(Format(t, null)); }
        public void AppendFormatted<T>(T t, string format) { if (Enabled) sb.Append(Format(t, format)); }
        public void AppendFormatted<T>(T t, int alignment) { AppendFormatted(t, alignment, null); }
        public void AppendFormatted<T>(T t, int alignment, string format)
        {
            if (!Enabled) return;
            var s = Format(t, format);
            sb.Append(alignment < 0 ? s.PadRight(-alignment) : s.PadLeft(alignment));
        }
        static string Format<T>(T t, string format)
        {
            object o = t;
            if (o == null) return "";
            var f = o as IFormattable;
            return f != null ? f.ToString(format, null) : o.ToString();
        }
        public override string ToString() { return sb == null ? "" : sb.ToString(); }
    }
    public class BepInExFatalLogInterpolatedStringHandler : BepInExLogInterpolatedStringHandler
    { public BepInExFatalLogInterpolatedStringHandler(int literalLength, int formattedCount, out bool isEnabled) : base(literalLength, formattedCount, LogLevel.Fatal, out isEnabled) { } }
    public class BepInExErrorLogInterpolatedStringHandler : BepInExLogInterpolatedStringHandler
    { public BepInExErrorLogInterpolatedStringHandler(int literalLength, int formattedCount, out bool isEnabled) : base(literalLength, formattedCount, LogLevel.Error, out isEnabled) { } }
    public class BepInExWarningLogInterpolatedStringHandler : BepInExLogInterpolatedStringHandler
    { public BepInExWarningLogInterpolatedStringHandler(int literalLength, int formattedCount, out bool isEnabled) : base(literalLength, formattedCount, LogLevel.Warning, out isEnabled) { } }
    public class BepInExMessageLogInterpolatedStringHandler : BepInExLogInterpolatedStringHandler
    { public BepInExMessageLogInterpolatedStringHandler(int literalLength, int formattedCount, out bool isEnabled) : base(literalLength, formattedCount, LogLevel.Message, out isEnabled) { } }
    public class BepInExInfoLogInterpolatedStringHandler : BepInExLogInterpolatedStringHandler
    { public BepInExInfoLogInterpolatedStringHandler(int literalLength, int formattedCount, out bool isEnabled) : base(literalLength, formattedCount, LogLevel.Info, out isEnabled) { } }
    public class BepInExDebugLogInterpolatedStringHandler : BepInExLogInterpolatedStringHandler
    { public BepInExDebugLogInterpolatedStringHandler(int literalLength, int formattedCount, out bool isEnabled) : base(literalLength, formattedCount, LogLevel.Debug, out isEnabled) { } }
}
