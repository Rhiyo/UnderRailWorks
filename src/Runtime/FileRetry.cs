// Replacing, moving and deleting Works' own files with a few more tries: on Windows another program can hold a file
// open for a moment just after it was written or just as it is replaced (an antivirus scanning it, OneDrive or a
// backup tool syncing the Documents folder, the search indexer), and File.Replace / File.Delete / File.Move then fail
// with a sharing violation or "access denied" that is gone a few hundred milliseconds later. Five tries over about
// 0.75 s (50, 100, 200, 400 ms apart), then the last error is thrown as before, for the caller to log. A missing
// file or folder isn't waited for. No game or FNA here (tests/Works.Tests runs it).
using System;
using System.IO;

namespace UnderRailWorks.Internal
{
    internal static class FileRetry
    {
        // The pauses between tries, in milliseconds (one more try than pauses).
        internal static readonly int[] Pauses = { 50, 100, 200, 400 };
        // How a pause is made (tests replace it).
        internal static Action<int> Sleep = ms => System.Threading.Thread.Sleep(ms);

        // Runs the action, again after each pause while it fails the way a held file does (IOException: a sharing
        // violation; UnauthorizedAccessException: "access denied" while a scanner has it). The last failure is thrown.
        internal static void Do(Action action)
        {
            for (int i = 0; ; i++)
            {
                try { action(); return; }
                catch (Exception ex)
                {
                    if (i >= Pauses.Length || !Passing(ex)) throw;
                }
                Sleep(Pauses[i]);
            }
        }

        // An error that can pass by itself: a file in use or access denied, not one that is missing or misnamed.
        internal static bool Passing(Exception ex)
        {
            if (ex is FileNotFoundException || ex is DirectoryNotFoundException || ex is PathTooLongException || ex is DriveNotFoundException) return false;
            return ex is IOException || ex is UnauthorizedAccessException;
        }

        // temp takes file's place: File.Replace when file exists (one step: a crash leaves the old file or the new,
        // never a cut one), a move when it doesn't.
        internal static void Replace(string temp, string file)
        {
            Do(() => { if (File.Exists(file)) File.Replace(temp, file, null); else File.Move(temp, file); });
        }

        // from becomes to, replacing a file already there (delete, then move: for files where the old content needn't
        // survive a crash, such as last run's log).
        internal static void MoveOver(string from, string to)
        {
            Do(() => { if (File.Exists(to)) File.Delete(to); File.Move(from, to); });
        }

        // Deletes the file if it is there.
        internal static void Delete(string file)
        {
            Do(() => { if (File.Exists(file)) File.Delete(file); });
        }
    }
}
