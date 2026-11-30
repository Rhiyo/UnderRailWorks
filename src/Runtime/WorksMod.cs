// UnderRailWorks: a mod's main class (as tModLoader's Mod). A mod DLL has one public class deriving from WorksMod;
// Works creates it, fills in Info, Log, Harmony and Settings, and calls:
//   Load()     after the mods it requires: add hook handlers, register settings and options (GetConfig, SettingsPage.Add).
//   PostLoad() after every mod's Load (as PostSetupContent): look at other mods (ModLoader.IsLoaded).
//   Unload()   before the mod's code is loaded again (works.reload, HotReload=1): anything Works doesn't know about
//              (threads, files, game objects it changed directly). What it registered through Works goes by itself.
// Switching a mod on or off (the main menu's Mods screen) applies at once: Unload, then everything Works knows it
// registered goes; switched on, Load and PostLoad run.
// The base class can grow (new virtuals, properties) without breaking mods built against an older Works.
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

public abstract partial class WorksMod
{ protected WorksMod() { }
    // What Works read about this mod (mod.json, folder, version, load state). Set before Load runs.
    public ModInfo Info { get; internal set; }
    // The mod's id (Info.Id): mod.json "id", or the folder name.
    public string Id { get { return Info.Id; } }
    // Lines in UnderRailWorks.log, marked with the mod's id: Info, Warn, Error, Debug (ModLog).
    public ModLog Log { get; internal set; }
    // A Harmony instance named after the mod, for patching the game where Works has no hook yet.
    internal Harmony Harmony { get; set; }
    // The mod's settings.ini as raw keys (defaults: SettingsDefaults, written on first start). GetConfig is the typed
    // way, with the mod's section in Options -> Works.
    public ModSettings Settings { get { return ModSettings.For(Id, SettingsDefaults); } }
    // Override to give settings.ini's starting text (written when the file doesn't exist yet); null: none.
    protected virtual string SettingsDefaults { get { return null; } }

    // The mod's ModConfig class (ModConfig.cs), loaded from settings.ini on first use.
    public T GetConfig<T>() where T : ModConfig { return ModConfig.Get<T>(Info); }

    // Called once when the mod is loaded (at startup, after the mods it requires; or when switched on or reloaded):
    // add hook handlers and settings here. An exception marks the mod failed and removes what it registered.
    public virtual void Load() { }
    // Called after every mod's Load, in load order: the place to look at other mods (ModLoader.IsLoaded). An
    // exception marks the mod failed, removes what it registered, and the mods requiring it go too.
    public virtual void PostLoad() { }
    // Called before the mod is switched off or its code reloaded (works.reload, HotReload=1), not at game exit: undo
    // what Works doesn't know about (threads, files, game objects changed directly). An exception is only logged.
    public virtual void Unload() { }
}

// A mod's lines in UnderRailWorks.log, marked with its id: "19:12:59.123 [Info ] mods: <id>: text". Built on
// WorksLog.Write with the source "mods: <id>"; which levels are written is UnderRailWorks.ini's Log (WorksLog.Level).
public sealed class ModLog
{
    readonly string id;
    internal ModLog(string id) { this.id = id; }
    // An Info line: what the mod did (written by default, Log=info).
    public void Info(string line) { WorksLog.Write(LogLevel.Info, "mods: " + id, line); }
    // A Warn line: something went wrong that the mod carries on from (written unless Log=error).
    public void Warn(string line) { WorksLog.Write(LogLevel.Warn, "mods: " + id, line); }
    // An Error line, always written whatever Log says.
    public void Error(string line) { WorksLog.Write(LogLevel.Error, "mods: " + id, line); }
    // A Debug line: details for finding a bug, written only with Log=debug. For a line that costs something to build,
    // check IsDebug first.
    public void Debug(string line) { WorksLog.Write(LogLevel.Debug, "mods: " + id, line); }
    // True when Debug lines are written (Log=debug in UnderRailWorks.ini): the same as
    // WorksLog.IsWritten(LogLevel.Debug), here beside Debug.
    public bool IsDebug { get { return WorksLog.IsWritten(LogLevel.Debug); } }
}

// The Works API's version and the game's. A mod's "works" in mod.json is compared with Version for information only (a
// log line and a note in the Mods screen): whether a mod loads is decided by what it uses (ModCheck: every Works member
// it calls must exist, with the same signature), not by the number.
public static class WorksApi
{
    // The API's version (docs/Versioning.md; a mod's "works" is compared with it for information only, see above).
    // Major: something mods could use was removed or changed. Minor: something was added. 0.x: a preview, each minor
    // may break. build.sh compares the API with api/UnderRailWorks.api.txt (the last release's) and fails on a
    // break this version doesn't account for. Change only these two numbers (the tools read them).
    internal const int Major = 0, Minor = 9;
    // This Works' API version (major.minor, e.g. 0.9).
    public static readonly Version Version = new Version(Major, Minor);

    // The game running (e.g. "1.3.1.2"; "?" when it can't be read). After a game update it differs from
    // MadeForGameVersion until Works is updated; most of Works usually still fits, and Unavailable says what doesn't.
    public static string GameVersion { get { try { return dm9.d == null ? "?" : dm9.d.ToString(); } catch (Exception) { return "?"; } } }
    // The game version this Works was made for (e.g. "1.3.1.2").
    public static string MadeForGameVersion { get { return FixVersion.ForGame; } }
    // Parts of Works that couldn't be set up in this game version (e.g. "party and exits"): their events never fire
    // and their calls do nothing. Empty normally. A mod that needs one can say so instead of misbehaving.
    public static IReadOnlyList<string> Unavailable { get { return UnderRailWorks.Internal.WorksHealth.Failed; } }
}
}
