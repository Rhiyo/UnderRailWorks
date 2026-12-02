// WorksTest: UnderRailWorks.log's levels and its low-level members (Nov 30 2026, group F).
//   wt.log: a line at each level through ModLog (Info, Warn, Error, Debug) and through WorksLog.Write (source
//           "wtsource"), then logs "log: level <WorksLog.Level>, debug written <IsDebug>, path <file name>, old <file name>".
//   wt.logseen: how many lines WorksLog.Written handed over since wt.log (it is added by wt.log, from then on), and
//           whether it saw wt.log's own lines with their level and source; logs "log: seen ...".
using System.Linq;
using UnderRailWorks;

public sealed partial class WorksTest
{
    int logSeen;
    readonly System.Collections.Generic.List<string> logMarks = new System.Collections.Generic.List<string>();
    bool logWatching;
    void LogTest()
    {
        Commands.Add(this, "wt.log", "wt.log: a line at each level (ModLog and WorksLog.Write); WorksLog.Written watched from now (LogTest.cs)", a =>
        {
            if (!logWatching)
            {
                logWatching = true;
                WorksLog.Written.Add(this, line =>
                {
                    logSeen++;
                    if (line.Text.StartsWith("wt.log mark")) logMarks.Add(line.Level + "|" + line.Source + "|" + line.Text);
                });
            }
            Log.Info("wt.log mark info");
            Log.Warn("wt.log mark warn");
            Log.Error("wt.log mark error (a test, not a problem)");
            Log.Debug("wt.log mark debug");
            WorksLog.Write(LogLevel.Info, "wtsource", "wt.log mark low-level info");
            WorksLog.Write(LogLevel.Debug, "wtsource", "wt.log mark low-level debug\nsecond line");
            var r = "level " + WorksLog.Level + ", debug written " + Log.IsDebug + " / " + WorksLog.IsWritten(LogLevel.Debug)
                + ", path " + System.IO.Path.GetFileName(WorksLog.Path) + ", old " + System.IO.Path.GetFileName(WorksLog.OldPath);
            Log.Info("log: " + r);
            return r;
        });
        Commands.Add(this, "wt.logseen", "wt.logseen: what WorksLog.Written handed over since wt.log (LogTest.cs)", a =>
        {
            var r = "seen " + logSeen + " lines; marks: " + string.Join("; ", logMarks.ToArray());
            Log.Info("log: " + r);
            return r;
        });
    }
}
