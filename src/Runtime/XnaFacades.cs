// XNA 4.0's assemblies by name, for mods made for the stock game that look XNA up at run time instead of through a
// reference: AppDomain.GetAssemblies() searched for "Microsoft.Xna.Framework.Game", Assembly.GetType on it, or
// Type.GetType("Microsoft.Xna.Framework.Vector2, Microsoft.Xna.Framework, Version=4.0.0.0, Culture=neutral,
// PublicKeyToken=842cf8be1de50553"). The game runs on FNA, so nothing of those names would be loaded. UnderRailWorks\xna\
// holds facades made at build time (src/Build/XnaFacades.cs, the names in src/Build/xna-types.txt): XNA 4.0's
// identity and a type forward to FNA for every type XNA had in that assembly, no code. Loaded into the default context
// before any mod's code, so they are listed and every lookup through them ends at FNA's own types (one Vector2, the
// one Works and the game use). A mod compiled against XNA binds to them too (its context falls back to the default
// one): the same FNA types its references got before the facades (ModCode.SharedAssembly).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace UnderRailWorks.Internal
{
    static class XnaFacades
    {
        static readonly Dictionary<string, Assembly> loaded = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
        static bool done;
        // Assembly.GetForwardedTypes is .NET Core's (Works compiles against .NET Framework's reference assemblies).
        static readonly MethodInfo Forwarded = typeof(Assembly).GetMethod("GetForwardedTypes", Type.EmptyTypes);

        // Once, before the first mod's code loads (ModLoader.Init).
        internal static void Load()
        {
            if (done) return;
            done = true;
            var folder = WorksHome.File("xna");
            string[] files;
            try { files = Directory.GetFiles(folder, "Microsoft.Xna.Framework*.dll"); }
            catch (Exception ex) { Log.Warn("mods: no XNA 4.0 facades (" + folder + ": " + ex.Message + "): mods that look XNA up by name won't find it"); return; }
            int types = 0;
            foreach (var f in files.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    var a = Assembly.LoadFrom(f);
                    loaded[a.GetName().Name] = a;
                    if (Forwarded != null) types += ((Type[])Forwarded.Invoke(a, null)).Length;
                }
                catch (Exception ex) { Log.Warn("mods: XNA 4.0 facade " + Path.GetFileName(f) + " not loaded: " + ex.Message); }
            }
            Log.Write("mods: XNA 4.0's assemblies answered by facades forwarding to FNA: " + string.Join(", ", loaded.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray()) + " (" + types + " types)");
        }

        // The loaded facade of that name, or null (not one of XNA 4.0's assemblies FNA has types of).
        internal static Assembly Find(string name)
        {
            Assembly a;
            return loaded.TryGetValue(name, out a) ? a : null;
        }
    }
}
