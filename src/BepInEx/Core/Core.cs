// UnderRailWorks' stand-in for BepInEx 6's BepInEx.Core: the API BepInEx plugins built for the stock game use, so the
// same plugin DLL runs on BepInEx and in Works unchanged (docs/BepInEx.md). Adapted from BepInEx (Copyright the BepInEx
// contributors), so src/BepInEx is licensed under the LGPL-2.1 (src/BepInEx/LICENSE), not MIT like the rest of Works.
// Names and behaviour follow BepInEx 6; logging goes to Works' log, paths are the game folder's BepInEx
// folder (beside Mods), so a plugin's .cfg file is the one it has with BepInEx. Works loads the plugins
// (src/Runtime/ForeignMods.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

[assembly: AssemblyVersion("6.0.0.0")]
[assembly: AssemblyTitle("BepInEx.Core (UnderRailWorks stand-in)")]

namespace BepInEx
{
    // A plugin's identity: [BepInPlugin("com.author.plugin", "Plugin Name", "1.0.0")] on its BasePlugin class.
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public class BepInPlugin : Attribute
    {
        public BepInPlugin(string GUID, string Name, string Version)
        {
            this.GUID = GUID; this.Name = Name;
            System.Version v; this.Version = System.Version.TryParse(StripSuffix(Version), out v) ? v : new System.Version(0, 0);
            VersionText = Version;
        }
        public string GUID { get; protected set; }
        public string Name { get; protected set; }
        public System.Version Version { get; protected set; }
        internal string VersionText;
        static string StripSuffix(string v) { if (v == null) return "0.0"; int i = v.IndexOfAny(new[] { '-', '+' }); v = i >= 0 ? v.Substring(0, i) : v; return v.Contains('.') ? v : v + ".0"; }
    }

    // Another plugin this one needs (HardDependency, the default) or loads after when present (SoftDependency).
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public class BepInDependency : Attribute
    {
        [Flags] public enum DependencyFlags { HardDependency = 1, SoftDependency = 2 }
        public BepInDependency(string DependencyGUID, DependencyFlags Flags = DependencyFlags.HardDependency) { this.DependencyGUID = DependencyGUID; this.Flags = Flags; VersionRange = null; }
        public BepInDependency(string guid, string version) : this(guid) { VersionRange = version; }
        public string DependencyGUID { get; protected set; }
        public DependencyFlags Flags { get; protected set; }
        public string VersionRange { get; protected set; }
    }

    // A plugin that can't run beside this one.
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public class BepInIncompatibility : Attribute
    {
        public BepInIncompatibility(string IncompatibilityGUID) { this.IncompatibilityGUID = IncompatibilityGUID; }
        public string IncompatibilityGUID { get; protected set; }
    }

    // The program a plugin is made for ("underrail.exe"); a plugin naming others only isn't loaded.
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public class BepInProcess : Attribute
    {
        public BepInProcess(string ProcessName) { this.ProcessName = ProcessName; }
        public string ProcessName { get; protected set; }
    }

    // BepInEx's folders. The BepInEx folder is beside the Mods folder: the game folder's (or a mod manager profile's).
    public static class Paths
    {
        static string Root { get { return Path.GetDirectoryName(Path.GetFullPath(UnderRailWorks.ModLoader.ModsFolder)); } }
        public static string GameRootPath { get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/'); } }
        public static string BepInExRootPath { get { return Path.Combine(Root, "BepInEx"); } }
        public static string ConfigPath { get { return Path.Combine(BepInExRootPath, "config"); } }
        public static string BepInExConfigPath { get { return Path.Combine(ConfigPath, "BepInEx.cfg"); } }
        public static string PluginPath { get { return Path.Combine(BepInExRootPath, "plugins"); } }
        public static string PatcherPluginPath { get { return Path.Combine(BepInExRootPath, "patchers"); } }
        public static string CachePath { get { return Path.Combine(BepInExRootPath, "cache"); } }
        public static string BepInExAssemblyDirectory { get { return Path.GetDirectoryName(typeof(Paths).Assembly.Location); } }
        public static string BepInExAssemblyPath { get { return typeof(Paths).Assembly.Location; } }
        public static string ExecutablePath { get { return Path.Combine(GameRootPath, "underrail.exe"); } }
        public static string ProcessName { get { return "underrail"; } }
        public static string ManagedPath { get { return GameRootPath; } }
        public static string[] DllSearchPaths { get { return new[] { GameRootPath }; } }
    }

    // A loaded plugin, as BepInEx describes it.
    public class PluginInfo
    {
        public BepInPlugin Metadata { get; internal set; }
        public IEnumerable<BepInProcess> Processes { get; internal set; }
        public IEnumerable<BepInDependency> Dependencies { get; internal set; }
        public IEnumerable<BepInIncompatibility> Incompatibilities { get; internal set; }
        public string Location { get; internal set; }
        public object Instance { get; internal set; }
        public string TypeName { get; internal set; }
        public override string ToString() { return Metadata == null ? base.ToString() : Metadata.Name + " " + Metadata.VersionText; }

        // Every plugin Works loaded, by GUID (what BepInEx's chainloader's Plugins lists).
        internal static readonly Dictionary<string, PluginInfo> Loaded = new Dictionary<string, PluginInfo>(StringComparer.Ordinal);
        // Called by Works for each plugin it creates.
        public static void Register(object instance, string location)
        {
            var t = instance.GetType();
            var meta = MetadataHelper.GetMetadata(t);
            if (meta == null) return;
            lock (Loaded) Loaded[meta.GUID] = new PluginInfo
            {
                Metadata = meta, Instance = instance, Location = location, TypeName = t.FullName,
                Processes = MetadataHelper.GetAttributes<BepInProcess>(t), Dependencies = MetadataHelper.GetDependencies(t),
                Incompatibilities = MetadataHelper.GetAttributes<BepInIncompatibility>(t),
            };
        }
    }

    public static class MetadataHelper
    {
        public static BepInPlugin GetMetadata(Type pluginType) { return (BepInPlugin)pluginType.GetCustomAttributes(typeof(BepInPlugin), false).FirstOrDefault(); }
        public static BepInPlugin GetMetadata(object plugin) { return plugin == null ? null : GetMetadata(plugin.GetType()); }
        public static T[] GetAttributes<T>(Type pluginType) where T : Attribute { return (T[])pluginType.GetCustomAttributes(typeof(T), true); }
        public static IEnumerable<T> GetAttributes<T>(object plugin) where T : Attribute { return GetAttributes<T>(plugin.GetType()); }
        public static IEnumerable<BepInDependency> GetDependencies(Type plugin) { return plugin.GetCustomAttributes(typeof(BepInDependency), true).Cast<BepInDependency>(); }
    }
}
