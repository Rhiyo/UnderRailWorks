// FileRetry (src/Runtime/FileRetry.cs): Works' file replaces, moves and deletes tried again for a moment when another
// program holds the file (an antivirus, OneDrive), and not when the error can't pass by itself.
using System;
using System.Collections.Generic;
using System.IO;
using UnderRailWorks.Internal;
using Xunit;

public class FileRetryTests : IDisposable
{
    readonly List<int> slept = new List<int>();
    readonly Action<int> sleepBefore = FileRetry.Sleep;
    readonly string dir = Path.Combine(Path.GetTempPath(), "works-fileretry-" + Guid.NewGuid().ToString("N"));

    public FileRetryTests() { FileRetry.Sleep = ms => slept.Add(ms); Directory.CreateDirectory(dir); }
    public void Dispose() { FileRetry.Sleep = sleepBefore; try { Directory.Delete(dir, true); } catch { } }

    [Fact]
    public void HeldFileIsTriedAgain()
    {
        int calls = 0;
        FileRetry.Do(() => { if (++calls < 3) throw new IOException("The process cannot access the file because it is being used by another process."); });
        Assert.Equal(3, calls);
        Assert.Equal(new[] { 50, 100 }, slept);     // a pause before each new try, none after the one that worked
    }

    [Fact]
    public void AccessDeniedIsTriedAgain()
    {
        int calls = 0;
        FileRetry.Do(() => { if (++calls < 2) throw new UnauthorizedAccessException(); });
        Assert.Equal(2, calls);
    }

    [Fact]
    public void GivesUpWithTheLastError()
    {
        int calls = 0;
        var ex = Assert.Throws<IOException>(() => FileRetry.Do(() => { throw new IOException("held " + ++calls); }));
        Assert.Equal(FileRetry.Pauses.Length + 1, calls);     // five tries
        Assert.Equal("held 5", ex.Message);
        Assert.Equal(FileRetry.Pauses, slept);
        int total = 0; foreach (var ms in slept) total += ms;
        Assert.InRange(total, 500, 1500);                     // "about a second", never a long freeze
    }

    [Fact]
    public void ErrorsThatCannotPassAreNotWaitedFor()
    {
        foreach (var error in new Exception[] { new FileNotFoundException(), new DirectoryNotFoundException(), new PathTooLongException(), new ArgumentException(), new InvalidOperationException() })
        {
            int calls = 0;
            Assert.Throws(error.GetType(), () => FileRetry.Do(() => { calls++; throw error; }));
            Assert.Equal(1, calls);
        }
        Assert.Empty(slept);
    }

    [Fact]
    public void ReplaceMoveOverAndDelete()
    {
        string file = Path.Combine(dir, "a.json"), temp = file + ".tmp";
        File.WriteAllText(temp, "first");
        FileRetry.Replace(temp, file);                        // no file yet: a move
        Assert.Equal("first", File.ReadAllText(file)); Assert.False(File.Exists(temp));
        File.WriteAllText(temp, "second");
        FileRetry.Replace(temp, file);                        // a file there: replaced
        Assert.Equal("second", File.ReadAllText(file)); Assert.False(File.Exists(temp));

        string old = Path.Combine(dir, "a.old");
        File.WriteAllText(old, "older");
        FileRetry.MoveOver(file, old);
        Assert.Equal("second", File.ReadAllText(old)); Assert.False(File.Exists(file));

        FileRetry.Delete(old); Assert.False(File.Exists(old));
        FileRetry.Delete(old);                                // nothing there: nothing done
        Assert.Throws<FileNotFoundException>(() => FileRetry.Replace(temp, file));     // no temp file: at once
        Assert.Empty(slept);
    }
}
