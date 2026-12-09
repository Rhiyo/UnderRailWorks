// RoundTrip <game folder> <output folder> <save folder | config.dat>...
// Each save folder is copied to <output>/<name>/ with global.dat, info.dat and every segment of every chunkN.dat loaded
// and written again on .NET 10 by the game's own code; config.dat likewise. Prints OK / FAIL per file (segments: one
// line per file, naming the failing segments). A rewritten chunkN.dat is its segments written again one after another:
// the .map files' offsets no longer match, so the output is for the stock-loader check, not for playing.
using System;
using System.Collections.Generic;
using System.Linq;
using UnderRailWorks.Internal;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

static class RoundTrip
{
    static int Main(string[] args)
    {
        string game = Path.GetFullPath(args[0]), output = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(output);
        var results = new StreamWriter(Path.Combine(output, "results.txt")) { AutoFlush = true };     // Wine doesn't pass the console through
        Console.SetOut(results);
        Assembly gameAssembly = null;
        AssemblyLoadContext.Default.Resolving += (ctx, name) =>
        {
            // Works' folder (<game>\UnderRailWorks: Works, FNA, the patched game check-saves.sh copies there), then the game's.
            string works = Path.Combine(game, "UnderRailWorks");
            if (name.Name == "underrail") return gameAssembly ??= ctx.LoadFromAssemblyPath(Path.Combine(works, "UnderRail.Game.exe"));
            foreach (var folder in new[] { works, game })
                foreach (var ext in new[] { ".dll", ".exe" })
                {
                    var p = Path.Combine(folder, name.Name + ext);
                    if (File.Exists(p)) return ctx.LoadFromAssemblyPath(p);
                }
            return null;
        };
        try { return Run(args, output); }
        catch (Exception ex) { Console.WriteLine("ROUND TRIP FAILED: " + ex); return 1; }
    }

    static int Run(string[] args, string output)
    {
        // The Works runtime's .NET 10 compatibility (Random surrogate), as FixStartup does in the game.
        typeof(CoreCompat).GetMethod("Startup", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        var resolver = (e6e)Activator.CreateInstance(typeof(bk3).Assembly.GetType("af9"), true);
        resolver.b(true); resolver.a(true); resolver.av1();
        AppDomain.CurrentDomain.AssemblyResolve += resolver.av0;
        bpo.RegisterService((ei2)resolver);
        resolver.d();
        typeof(dds).GetField("a").SetValue(null, resolver);
        long version = (long)typeof(eh9).GetField("c").GetValue(null);
        Console.WriteLine("runtime " + Environment.Version + ", data model version " + version);
        int bad = 0;
        for (int i = 2; i < args.Length; i++)
        {
            string src = Path.GetFullPath(args[i]);
            if (File.Exists(src))
            {
                Directory.CreateDirectory(output);
                bad += One(src, Path.Combine(output, Path.GetFileName(src)), version);
                continue;
            }
            string dst = Path.Combine(output, Path.GetFileName(src));
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            foreach (var f in Directory.GetFiles(src, "*.dat").Select(Path.GetFileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
                bad += f.StartsWith("chunk", StringComparison.OrdinalIgnoreCase) ? Chunk(Path.Combine(src, f), Path.Combine(dst, f), version)
                    : One(Path.Combine(src, f), Path.Combine(dst, f), version);
        }
        Console.WriteLine("result: " + bad + " failed");
        return bad;
    }

    // Every segment of a chunkN.dat, each loaded and written again; the file rewritten from them.
    static int Chunk(string src, string dst, long version)
    {
        string label = Path.GetFileName(Path.GetDirectoryName(src)) + "/" + Path.GetFileName(src);
        var segs = Segments(src); var failed = new List<string>();
        string tin = Path.Combine(Path.GetTempPath(), "roundtrip-in.dat"), tout = Path.Combine(Path.GetTempPath(), "roundtrip-out.dat");
        using (var output = File.Create(dst))
            for (int n = 0; n < segs.Count; n++)
            {
                try
                {
                    File.WriteAllBytes(tin, segs[n]);
                    if (Compressed(segs[n])) eoq.SerializeToBinaryFileCompressed(tout, eoq.DeserializeFromBinaryFileCompressed<object>(tin, dds.a(), true), dds.a(), version, true);
                    else eoq.SerializeToBinaryFile(tout, eoq.DeserializeFromBinaryFile<object>(tin, dds.a(), true), dds.a(), version, true);
                    var b = File.ReadAllBytes(tout); output.Write(b, 0, b.Length);
                }
                catch (Exception ex)
                {
                    var e = ex; while (e.InnerException != null) e = e.InnerException;
                    failed.Add("#" + n + " " + e.GetType().Name + ": " + e.Message);
                    output.Write(segs[n], 0, segs[n].Length);     // the original, so the other segments still line up for the stock check
                }
            }
        if (failed.Count == 0) { Console.WriteLine("OK   " + label + " (" + segs.Count + " segments)"); return 0; }
        foreach (var f in failed) Console.WriteLine("FAIL " + label + " " + f);
        return failed.Count;
    }

    static int One(string src, string dst, long version)
    {
        string name = Path.GetFileName(src), label = Path.GetFileName(Path.GetDirectoryName(src)) + "/" + name;
        try
        {
            if (name == "info.dat")
            {
                var o = eoq.DeserializeFromBinaryFile<a3r>(src, dds.a(), true);
                eoq.SerializeToBinaryFile(dst, o, dds.a(), version, true);
            }
            else if (name == "config.dat")
            {
                var o = eoq.DeserializeFromBinaryFileCompressed<ls>(src, dds.a(), true);
                eoq.SerializeToBinaryFileCompressed(dst, o, dds.a(), version, true);
            }
            else
            {
                var o = eoq.DeserializeFromBinaryFileCompressed<object>(src, dds.a(), true);
                eoq.SerializeToBinaryFileCompressed(dst, o, dds.a(), version, true);
            }
            Console.WriteLine("OK   " + label);
            return 0;
        }
        catch (Exception ex)
        {
            var e = ex; while (e.InnerException != null) e = e.InnerException;
            Console.WriteLine("FAIL " + label + ": " + e.GetType().Name + ": " + e.Message);
            return 1;
        }
    }

    // A game data file's segments: each starts with the game's 16-byte file magic (then the 8-byte data model version),
    // compressed when a gzip stream follows. The save's chunkN.dat files hold many (the zones and areas, indexed by
    // the .map files); the other files one.
    static readonly byte[] Magic = { 0xf9, 0x53, 0x8b, 0x83, 0x1f, 0x36, 0x32, 0x43, 0xba, 0xae, 0x0d, 0x17, 0x86, 0x5d, 0x08, 0x54 };
    static List<byte[]> Segments(string path)
    {
        var b = File.ReadAllBytes(path);
        var starts = new List<int>();
        for (int i = 0; i + 16 <= b.Length; i++)
        {
            if (b[i] != Magic[0]) continue;
            int k = 1; while (k < 16 && b[i + k] == Magic[k]) k++;
            if (k == 16) { starts.Add(i); i += 15; }
        }
        var segs = new List<byte[]>();
        for (int s = 0; s < starts.Count; s++)
        {
            int end = s + 1 < starts.Count ? starts[s + 1] : b.Length;
            var seg = new byte[end - starts[s]]; Array.Copy(b, starts[s], seg, 0, seg.Length); segs.Add(seg);
        }
        return segs;
    }
    static bool Compressed(byte[] seg) { return seg.Length > 26 && seg[24] == 0x1f && seg[25] == 0x8b; }
}
