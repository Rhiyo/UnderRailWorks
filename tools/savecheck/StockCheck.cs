// Save compatibility check, the stock side: loads save files (global.dat, info.dat, every segment of every chunkN.dat)
// and config.dat with the
// stock game's own loader (eoq + its binder dds), as the stock game does. Run under Proton's Wine Mono in a folder
// holding the stock underrail.exe, so it resolves types exactly like the stock game under Proton.
// Usage: StockCheck.exe <results file> <save folder or .dat file>...
using System;
using System.Collections.Generic;
using System.IO;

static class StockCheck
{
    static int Main(string[] args)
    {
        var lines = new List<string>();
        int bad = 0, ok = 0;
        try
        {
            // As tb.Initialize does: the game's type resolver for its data files.
            var resolver = (e6e)Activator.CreateInstance(typeof(bk3).Assembly.GetType("af9"), true);
            resolver.b(true); resolver.a(true); resolver.av1();
            AppDomain.CurrentDomain.AssemblyResolve += resolver.av0;
            bpo.RegisterService((ei2)resolver);
            resolver.d();
            typeof(dds).GetField("a").SetValue(null, resolver);
            // The game's resolver caches types by name alone, and a save's areas name XNA's types (Color, Vector2/3,
            // Point...) in their member types by the library that wrote them: "WineMono.FNA" from the stock game under
            // Proton, "FNA" from Works. The game resolves those through that cache, filled from its own data long before
            // a save is read (resave.sh: the stock game started cold loads such a save). Filled here the same way, for
            // XNA's value types, so the check isn't stricter than the game.
            var xna = Type.GetType("Microsoft.Xna.Framework.Color, Microsoft.Xna.Framework, Version=4.0.0.0, Culture=neutral, PublicKeyToken=842cf8be1de50553", true).Assembly;
            foreach (var t in xna.GetExportedTypes())
                if (t.IsValueType && !t.IsEnum && t.Namespace == "Microsoft.Xna.Framework") resolver.av3(t.FullName, xna.FullName, false);
            lines.Add("runtime: " + Environment.Version + (Type.GetType("Mono.Runtime") != null ? " (Mono)" : "") + ", game: " + typeof(bk3).Assembly.Location);
            for (int i = 1; i < args.Length; i++)
            {
                var files = new List<string>();
                if (Directory.Exists(args[i])) files.AddRange(Directory.GetFiles(args[i], "*.dat"));
                else files.Add(args[i]);
                // In the game's order: global.dat, info.dat, then the areas in chunkN.dat.
                files.Sort((x, y) => Rank(x) != Rank(y) ? Rank(x) - Rank(y) : StringComparer.OrdinalIgnoreCase.Compare(x, y));
                foreach (var file in files)
                foreach (var part in Parts(file))
                {
                    string path = part.Key;
                    string label = Path.GetFileName(Path.GetDirectoryName(file)) + "/" + Path.GetFileName(file) + part.Value;
                    try
                    {
                        string name = Path.GetFileName(file);
                        // As the game reads them: config.dat (ls) and info.dat (a3r, the save list entry, uncompressed).
                        object o = name == "config.dat" ? (object)eoq.DeserializeFromBinaryFileCompressed<ls>(path, dds.a(), true)
                            : name == "info.dat" ? (object)eoq.DeserializeFromBinaryFile<a3r>(path, dds.a(), true)
                            : name.EndsWith(".char") ? (object)ajk.a(path)     // an exported character, as the import dialog reads it
                            : IsCompressed(path) ? eoq.DeserializeFromBinaryFileCompressed<object>(path, dds.a(), true)
                            : eoq.DeserializeFromBinaryFile<object>(path, dds.a(), true);
                        lines.Add("OK   " + label + " -> " + (o == null ? "null" : o.GetType().FullName));
                        ok++;
                    }
                    catch (Exception ex)
                    {
                        var e = ex; while (e.InnerException != null) e = e.InnerException;
                        lines.Add("FAIL " + label + ": " + e.GetType().Name + ": " + e.Message.Replace("\n", " "));
                        bad++;
                    }
                }
            }
        }
        catch (Exception ex) { lines.Add("CHECKER FAILED: " + ex); bad++; }
        lines.Add("result: " + ok + " ok, " + bad + " failed");
        File.WriteAllLines(args[0], lines.ToArray());
        return bad;
    }

    // The files to load for one .dat file, with a label suffix: itself, or for a chunkN.dat each segment written to a
    // temporary file (" #3").
    static IEnumerable<KeyValuePair<string, string>> Parts(string file)
    {
        if (!Path.GetFileName(file).StartsWith("chunk", StringComparison.OrdinalIgnoreCase)) { yield return new KeyValuePair<string, string>(file, ""); yield break; }
        var segs = Segments(file);
        for (int n = 0; n < segs.Count; n++)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "stockcheck-segment.dat");
            File.WriteAllBytes(tmp, segs[n]);
            yield return new KeyValuePair<string, string>(tmp, " #" + n);
        }
    }
    static int Rank(string f) { var n = Path.GetFileName(f).ToLowerInvariant(); return n == "global.dat" ? 0 : n.StartsWith("chunk") ? 2 : 1; }
    static bool IsCompressed(string path) { var b = new byte[27]; using (var f = File.OpenRead(path)) f.Read(b, 0, 27); return Compressed(b); }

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
