// Adapted from BepInEx (Copyright the BepInEx contributors); LGPL-2.1, see src/BepInEx/LICENSE.
// UnderRailWorks' stand-in for BepInEx 6's BepInEx.NET.Common (see ../Core/Core.cs): the base class of a .NET
// Framework BepInEx plugin. Works creates the plugin and calls Load (src/Runtime/ForeignMods.cs).
using System;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;

[assembly: AssemblyVersion("6.0.0.0")]
[assembly: AssemblyTitle("BepInEx.NET.Common (UnderRailWorks stand-in)")]

namespace BepInEx.NET.Common
{
    public abstract class BasePlugin
    {
        protected BasePlugin()
        {
            var metadata = MetadataHelper.GetMetadata(this);
            if (metadata == null) throw new InvalidOperationException(GetType().FullName + " has no [BepInPlugin] attribute");
            Log = Logger.CreateLogSource(metadata.Name);
            Config = new ConfigFile(Path.Combine(Paths.ConfigPath, metadata.GUID + ".cfg"), false, metadata);
            HarmonyInstance = new HarmonyLib.Harmony("BepInEx.Plugin." + metadata.GUID);
        }
        public ManualLogSource Log { get; private set; }
        public ConfigFile Config { get; private set; }
        // A Harmony instance with the id "BepInEx.Plugin.<GUID>", as BepInEx gives every plugin (settable, as there).
        public HarmonyLib.Harmony HarmonyInstance { get; set; }
        public abstract void Load();
        // True: the plugin undid what Load did (BepInEx's default is false: it can't be unloaded).
        public virtual bool Unload() { return false; }
    }
}
