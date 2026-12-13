// UnderRailWorks: key bindings for mods, in the game's own Controls tab. A mod registers an action with a default key;
// it appears in Options -> Controls after the game's bindings ("Minimap: show or hide"), where the player rebinds it
// with the game's own key-capture row and conflict check, and the mod reads it (Pressed/Down). Each mod's settings
// page lists its keys; a SettingsPage.KeyField puts the game's key-capture field on a mod's own page. Keybind.Rebind
// sets one from code; Keybinds.Changed tells of either. Every mod key should go through this: one place for the player to see and change them.
// How it sits in the game (measured from its code): the Controls list (ar4) holds Hotkey values and builds a row (cbx)
// per value; a row's label is d1o.c(hotkey), its key d1o.a(hotkey), and Accept saves it with cbx.a(settings) into
// config.dat. Mod actions get Hotkey values far outside the game's (100000 + n): Works answers label and key for them
// and saves them in the mod's settings file, so config.dat never holds anything of a mod's.
//   var toggle = Keybinds.Add(this, "toggle", "Show or hide the minimap", Keys.F7);
//   if (toggle.Pressed) ...
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework.Input;
using TimelapseVertigo.Common.Settings;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// A mod's key binding (Keybinds.Add): its key, label, and whether it is pressed or held.
public sealed class Keybind
{ internal Keybind() { }
    internal Hotkey Slot;
    internal string ModName;
    internal bool Active = true;     // false: its mod was switched off or reloaded (the slot stays for when it comes back)
    // The id of the mod that added it.
    public string Mod { get; internal set; }
    // Its id within the mod (Keybinds.Add's id).
    public string Id { get; internal set; }
    // What the Controls tab shows after the mod's name (Keybinds.Add's label).
    public string Label { get; internal set; }
    // The key the mod asked for (Keys.None: unbound by default).
    public Keys DefaultKey { get; internal set; }
    // The key bound now: the player's choice, else the default (Keys.None: unbound, also when the default was taken by
    // another mod's key or one of the game's).
    public Keys Key { get; internal set; }
    // True on the update the key went down. Not while typing in a text box (the
    // game's own hotkeys don't fire then either), nor while the Options window is open (binding a game key there
    // mustn't run a mod's action).
    // Also true, whatever the keyboard says, for this keybind inside its own Press().
    public bool Pressed
    {
        get
        {
            if (!Active) return false;
            if (ReferenceEquals(pressing, this)) { pressRead = true; return true; }
            return Key != Keys.None && !Input.Typing && !OptionsOpen && Input.Pressed(Key);
        }
    }
    [ThreadStatic] static Keybind pressing;     // the keybind whose Press() is running on this thread
    [ThreadStatic] static bool pressRead;       // ... and whether its Pressed was read meanwhile
    static bool OptionsOpen { get { var o = UiHooks.CurrentOptions; return o != null && o.Parent != null; } }
    // True while the key is held. Not while typing in a text box; unlike Pressed, also while the Options window is
    // open.
    public bool Down { get { return Active && Key != Keys.None && !Input.Typing && Input.Down(Key); } }
    internal string SettingKey { get { return "key." + Id; } }

    // Does what the key going down does, without the key (bound or not, also while typing or with Options open): runs
    // its mod's GameEvents.Update handlers once, now (GameUpdate.Seconds 0), with Pressed true for this keybind alone;
    // Down and every other keybind stay as the keyboard has them. For another way to set off a mod's key action: an
    // on-screen button, a controller mapping, a key that was pressed on another machine (inside Party.As for a party
    // member as World.Player). It reaches only code that reads Pressed in a GameEvents.Update handler (the usual
    // place); the mod's other Update handlers run too, as in any update. Returns true when a handler read this
    // keybind's Pressed (the action had its chance to run); false when none did, the keybind's mod is switched off, or
    // a Press is already running on this thread. A handler that throws is reported as its mod's error, as in any
    // update.
    public bool Press()
    {
        if (!Active || pressing != null) return false;
        pressing = this; pressRead = false;
        try
        {
            var e = new GameUpdate();
            GameEvents.Update.RunFor(Mod, h => h(e));
            return pressRead;
        }
        finally { pressing = null; pressRead = false; }
    }

    // Binds the action to key (Keys.None: unbound) and saves it in the mod's settings file (key.<id>), as rebinding it
    // in Options -> Controls does; Keybinds.Changed runs when the key differs from the one bound. A key that another
    // action already uses (any other mod action, the same mod's other actions included, or one of the game's own) is
    // bound anyway (both act, as with a key the player chose: Keybinds.Add) and the clash is logged. Returns false
    // then; true when no other action uses the key, or for Keys.None. The game's own keys can only be checked once its
    // settings are loaded: before that (early in a mod's Load) only mods' actions count.
    public bool Rebind(Keys key)
    {
        Keybinds.Set(this, key, false);
        return Keybinds.ClashOf(this, key) == null;
    }
}

// What Keybinds.Changed passes: the keybind, its key before and now, and where it was changed.
public sealed class KeybindChange
{ internal KeybindChange() { }
    // The keybind (Keybind.Key is already the new key).
    public Keybind Keybind { get; internal set; }
    // The key it had before (Keys.None: unbound).
    public Keys OldKey { get; internal set; }
    // The key it has now (Keys.None: unbound).
    public Keys Key { get; internal set; }
    // True when the player rebound it in the Options window (the Controls tab, or a SettingsPage.KeyField), on
    // Accept; false when a mod called Keybind.Rebind.
    public bool InOptions { get; internal set; }
}

// Key bindings for mods, in the game's Controls tab, and the keys of the game's own actions.
public static class Keybinds
{
    const int First = 100000;
    static readonly List<Keybind> all = new List<Keybind>();

    // Registers an action (call from Load). id: unique within the mod (any case), letters, digits, '_', '-' and '.'
    // between them (ArgumentException otherwise; ArgumentNullException without a mod); label: what the Controls tab
    // shows after the mod's name ("Minimap: Show/hide"): keep it short, the column is narrow. The player's key is kept
    // in the mod's settings file (key.<id>). The action leaves the Controls tab when the mod is switched off or
    // reloaded, and comes back with its key when the mod adds it again.
    public static Keybind Add(WorksMod mod, string id, string label) { return Add(mod, id, label, Keys.None); }     // unbound by default
    // Registers an action with a default key (as the Add above). The default starts unbound when another mod's key
    // already has it, or, once the game's keys are loaded, when it is one of the game's own; a key the player chose is
    // kept (both act). Adding the same id again returns the same Keybind with the new label and default.
    // (Not an optional parameter: an enum default value makes the build's retargeting resolve XNA itself.)
    public static Keybind Add(WorksMod mod, string id, string label, Keys defaultKey)
    {
        if (mod == null) throw new ArgumentNullException("mod");
        if (id == null) throw new ArgumentNullException("id");
        foreach (var part in id.Split('.')) ModIds.CheckContentId("keybind", part);
        var existing = all.FirstOrDefault(k => string.Equals(k.Mod, mod.Id, StringComparison.OrdinalIgnoreCase) && string.Equals(k.Id, id, StringComparison.OrdinalIgnoreCase));
        if (existing != null)     // a reloaded mod: same slot, its new texts
        {
            existing.Label = label; existing.DefaultKey = defaultKey;
            // Another mod may have taken its key while it was off: the same rule as a new keybind (a default yields, a
            // key the player chose is kept and both are named).
            var taken = all.FirstOrDefault(k => k != existing && k.Active && k.Key != Keys.None && k.Key == existing.Key);
            if (taken != null && mod.Settings.Get(existing.SettingKey) == null)
            {
                Log.Write("keys: " + existing.ModName + " (" + existing.Label + ") wanted " + existing.Key + ", already " + taken.ModName + "'s (" + taken.Label + "): unbound, set one in Options -> Controls");
                existing.Key = Keys.None;
            }
            else if (taken != null) Log.Write("keys: " + existing.ModName + " (" + existing.Label + ") and " + taken.ModName + " (" + taken.Label + ") both use " + existing.Key + ": change one in Options -> Controls");
            existing.Active = true;
            return existing;
        }
        var k2 = new Keybind { Slot = (Hotkey)(First + all.Count), Mod = mod.Id, ModName = mod.Info.Name, Id = id, Label = label, DefaultKey = defaultKey };
        Keys key;
        var saved = mod.Settings.Get(k2.SettingKey);
        k2.Key = saved != null && Enum.TryParse(saved, true, out key) ? key : defaultKey;
        var clash = all.FirstOrDefault(k => k.Active && k.Key != Keys.None && k.Key == k2.Key);
        if (clash != null && saved == null)
        {
            // Two mods' defaults: the first keeps it, this one starts unbound (one key, one action).
            Log.Write("keys: " + k2.ModName + " (" + k2.Label + ") wanted " + k2.Key + ", already " + clash.ModName + "'s (" + clash.Label + "): unbound, set one in Options -> Controls");
            k2.Key = Keys.None;
        }
        else if (clash != null) Log.Write("keys: " + k2.ModName + " (" + k2.Label + ") and " + clash.ModName + " (" + clash.Label + ") both use " + k2.Key + ": change one in Options -> Controls");
        all.Add(k2);
        return k2;
    }

    // The game's own keys (its Controls tab: cnk.aq1().e().c(), Hotkey -> key), once they are loaded: a mod's default
    // on one of them starts unbound (G is the game's Crafting, H its..., they'd both fire); a key the player set is only
    // reported. Run from Works' update until the game's table exists.
    static int gameChecked;     // how many of all were checked (keys added later, by a reload or Abilities.Add, are checked too)
    internal static void CheckGameKeys()
    {
        if (gameChecked >= all.Count) return;
        var game = ces.a();
        var table = game == null || game.aq1() == null || game.aq1().e() == null ? null : game.aq1().e().c();
        if (table == null || table.Count == 0) return;
        if (gameChecked == 0) Log.Write("keys: the game's: " + string.Join(", ", table.Where(kv => (int)kv.Key < First && kv.Value != Keys.None).OrderBy(kv => kv.Value.ToString()).Select(kv => kv.Value + "=" + kv.Key)));
        var fresh = all.Skip(gameChecked).ToList();
        gameChecked = all.Count;
        foreach (var k in fresh)
        {
            if (k.Key == Keys.None) continue;
            var hit = table.Where(kv => (int)kv.Key < First && kv.Value == k.Key).Select(kv => kv.Key).FirstOrDefault();
            if ((int)hit == 0 && !table.Any(kv => (int)kv.Key < First && kv.Value == k.Key)) continue;
            var mod = ModLoader.Find(k.Mod);
            bool chosen = mod != null && mod.Instance != null && mod.Instance.Settings.Get(k.SettingKey) != null;
            if (chosen) { Log.Write("keys: " + k.ModName + " (" + k.Label + ") uses " + k.Key + ", also the game's " + hit + ": both act"); continue; }
            Log.Write("keys: " + k.ModName + " (" + k.Label + ") wanted " + k.Key + ", the game's " + hit + ": unbound, set one in Options -> Controls");
            k.Key = Keys.None;
        }
    }

    // After a mod's keybind got another key: the player rebound it in Options (Controls tab or SettingsPage.KeyField;
    // run on Accept, once per keybind that changed) or a mod called Keybind.Rebind. The new key is already bound and
    // saved in the mod's settings file. Not run when the key stays the same.
    public static readonly Hook<Action<KeybindChange>> Changed = new Hook<Action<KeybindChange>>("Keybinds.Changed");

    // k bound to key and saved (key.<id> in its mod's settings file); Changed runs when it differs. A clash is logged.
    internal static void Set(Keybind k, Keys key, bool inOptions)
    {
        var old = k.Key;
        k.Key = key;
        ModSettings.For(k.Mod).Set(k.SettingKey, key.ToString());
        if (old == key) return;
        var clash = ClashOf(k, key);
        Log.Write("keys: " + k.ModName + " (" + k.Label + ") now " + Name(key) + (inOptions ? " (Options)" : " (Rebind)") + (clash == null ? "" : ", also " + clash + "'s: both act"));
        if (Changed.Any) { var e = new KeybindChange { Keybind = k, OldKey = old, Key = key, InOptions = inOptions }; Changed.Run(h => h(e)); }
    }

    // Who else uses key: another mod's action ("Mod (Label)") or one of the game's ("the game's Hotkey"); null: nobody
    // (or Keys.None).
    internal static string ClashOf(Keybind k, Keys key)
    {
        if (key == Keys.None) return null;
        var other = all.FirstOrDefault(x => x != k && x.Active && x.Key == key);
        if (other != null) return other.ModName + " (" + other.Label + ")";
        var game = ces.a();
        var table = game == null || game.aq1() == null || game.aq1().e() == null ? null : game.aq1().e().c();
        if (table == null) return null;
        foreach (var kv in table) if ((int)kv.Key < First && kv.Value == key) return "the game's " + kv.Key;
        return null;
    }

    // A mod's keys, in the order added (for its settings page); empty when it has none.
    public static IList<Keybind> Of(WorksMod mod) { return OfId(mod == null ? null : mod.Id); }
    internal static IList<Keybind> OfId(string modId) { return all.Where(k => k.Active && string.Equals(k.Mod, modId, StringComparison.OrdinalIgnoreCase)).ToList(); }
    // Every running mod's keys, in the order added (Keybind.Mod says whose each is; Of(mod) for one mod's): a new list
    // each call, so keep it rather than ask every frame. A mod switched off or reloaded takes its keys out until it
    // adds them again.
    public static IList<Keybind> All { get { return all.Where(k => k.Active).ToList(); } }

    // The key the game's own setting binds to one of its actions (its Hotkey names, e.g. "EndTurn", "Inventory").
    // Keys.None: no such action, or unbound.
    public static Keys GameKey(string action)
    {
        try { var hk = (TimelapseVertigo.Common.Settings.Hotkey)Enum.Parse(typeof(TimelapseVertigo.Common.Settings.Hotkey), action, true); return d1o.a(hk); }
        catch { return Keys.None; }
    }
    // A key's name for showing: "(none)" for Keys.None, else the Keys name ("F7", "OemTilde").
    public static string Name(Keys key) { return key == Keys.None ? "(none)" : key.ToString(); }

    // A mod switched off or reloaded: its actions leave the Controls tab and stop acting (their slots stay: Add brings
    // them back with the player's key).
    internal static void Forget(string mod) { foreach (var k in all) if (string.Equals(k.Mod, mod, StringComparison.OrdinalIgnoreCase)) k.Active = false; }

    static Keybind Find(Hotkey h) { int i = (int)h - First; return i >= 0 && i < all.Count ? all[i] : null; }

    // --- The hooks ------------------------------------------------------------------------------------------------
    internal static void Install(HarmonyLib.Harmony harmony)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(Keybinds).GetMethod(n, any));
        harmony.Patch(typeof(d1o).GetMethod("c", any, null, new[] { typeof(Hotkey) }, null), prefix: m("LabelOf"));
        harmony.Patch(typeof(d1o).GetMethod("a", any, null, new[] { typeof(Hotkey) }, null), prefix: m("KeyOf"));
        harmony.Patch(typeof(cbx).GetMethod("a", any, null, new[] { typeof(ls) }, null), prefix: m("Save"));
        harmony.Patch(typeof(ar4).GetMethods(any).First(x => x.Name == "a" && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType == typeof(esj)), prefix: m("AddRows"));
    }

    // ar4.a(size) builds the rows from its list (field b): the mods' actions go at its end.
    static readonly FieldInfo ListField = typeof(ar4).GetField("b", BindingFlags.Instance | BindingFlags.NonPublic);
    static void AddRows(ar4 __instance)
    { try {
        var list = ListField.GetValue(__instance) as List<Hotkey>;
        if (list == null) return;
        foreach (var k in all) if (!k.Active) list.Remove(k.Slot); else if (!list.Contains(k.Slot)) list.Add(k.Slot);
    } catch (Exception ex_) { PatchGuard.Failed("Keybinds.AddRows", ex_); }
    }

    static bool LabelOf(Hotkey __0, ref string __result)
    { try {
        var k = Find(__0);
        if (k == null) return true;
        __result = k.ModName + ": " + k.Label;
        return false;
    } catch (Exception ex_) { PatchGuard.Failed("Keybinds.LabelOf", ex_); return true; }
    }

    static bool KeyOf(Hotkey __0, ref Keys __result)
    { try {
        var k = Find(__0);
        if (k == null) return true;
        __result = k.Key;
        return false;
    } catch (Exception ex_) { PatchGuard.Failed("Keybinds.KeyOf", ex_); return true; }
    }

    // cbx.a(settings) on Accept: a mod's row is saved in the mod's settings file, not in config.dat.
    static readonly FieldInfo RowHotkey = typeof(cbx).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).First(f => f.FieldType == typeof(Hotkey));
    static readonly MethodInfo RowKey = typeof(cbx).GetMethod("d", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
    static bool Save(cbx __instance)
    { try {
        var k = Find((Hotkey)RowHotkey.GetValue(__instance));
        if (k == null) return true;
        Set(k, (Keys)Convert.ToInt32(RowKey.Invoke(__instance, null)), true);     // cbx.d(): XNA's Keys in its signature
        return false;
    } catch (Exception ex_) { PatchGuard.Failed("Keybinds.Save", ex_); return true; }
    }
}
}
