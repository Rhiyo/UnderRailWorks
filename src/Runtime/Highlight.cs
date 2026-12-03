// UnderRailWorks: the game's highlighting (what holding Highlight, Tab by default, shows), decided by Works so mods can
// turn it on without the key.
// How it sits in the game (measured from its code, UnderRail 1.3.1.2): the Highlight key (Hotkey.Highlight) is read
// held in exactly two places, both in eg0 (the world's layer builder), each as
// `keyboard.IsKeyDown(d1o.a(Hotkey.Highlight)) || keyboard.IsKeyDown(d1o.a(Hotkey.ReverseHighlight))`:
//   - the creature outline builder (the method with ldstr "Outline"): outlines on every creature in view (unless the
//     game's Character Outlines option is Never);
//   - the interactive-object pass (eg0.a(e5q, e6d, a7m)): containers, doors and other usable objects drawn unobscured
//     and highlighted.
// The Reverse Highlight key's third reader (mv's update: a7m.ac) only reverses the order the mouse picks layers in
// (the object behind first); it isn't part of "highlighting is on" and Works leaves it alone. The game's other hotkeys
// are presses (dka's key-down handler), never read as held.
// Each Highlight read is followed by a call to HighlightHooks.Held(down): the game's answer, or true while a mod
// requests highlighting. With no request it returns the game's own value (pass-through).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework.Input;
using TimelapseVertigo.Common.Settings;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// The game's highlighting: what holding the Highlight key (Tab by default; Options -> Controls) shows: outlines on the
// creatures in view and the interactive objects (containers, doors...) highlighted. Mods can turn it on without the
// key (Request) and ask whether it is on (IsOn). The low-level side of creature outlines is Outlines (hidden
// outlines for a mod's own drawing); Highlight is the game's own, visible one.
public static class Highlight
{
    static readonly Outlines.Asks Requests = new Outlines.Asks("Highlight.Request");
    internal static bool Requested() { return Requests.Any(); }

    // Turns the game's highlighting on while wanted returns true (asked whenever the game checks the Highlight key:
    // for each creature and usable object in view, every frame, while the key isn't held: keep it cheap), as if the player held the key; the key still works as stock when no
    // request says yes. A wanted that throws counts as false and is reported; one that fails 10 times in a row is
    // switched off (the hooks' rule). Taken back with Highlight.RemoveRequest; gone when the mod is reloaded or
    // switched off. The Reverse Highlight key's other effect (the mouse picks what is behind first) isn't turned on.
    public static void Request(WorksMod mod, Func<bool> wanted) { Requests.Add(mod, wanted); }
    // Takes back a question given to Highlight.Request (the same delegate). Nothing happens if it isn't there.
    public static void RemoveRequest(WorksMod mod, Func<bool> wanted) { Requests.Remove(mod, wanted); }

    // True while the game highlights: the player holds the Highlight or Reverse Highlight key (as bound in Options ->
    // Controls), or a mod's Highlight.Request says yes. For mods drawing markers of their own along with it. (The
    // game's Character Outlines option Never still keeps creature outlines off; objects are highlighted anyway.)
    public static bool IsOn { get { return KeyHeld("Highlight") || KeyHeld("ReverseHighlight") || Requested(); } }
    static bool KeyHeld(string action) { var k = Keybinds.GameKey(action); return k != Keys.None && Input.Down(k); }

    // --- The hooks ---------------------------------------------------------------------------------------------------
    // Every eg0 method reading the Highlight key held: ldc Hotkey.Highlight; call d1o.a(Hotkey); call IsKeyDown.
    const int Sites = 2;
    static bool IsRead(List<CodeInstruction> list, int k, int highlight)
    {
        var m = list[k].operand as MethodInfo; var key = list[k - 1].operand as MethodInfo;
        return m != null && m.Name == "IsKeyDown" && key != null && key.DeclaringType == typeof(d1o) && list[k - 2].LoadsConstant(highlight);
    }
    internal static void Install(Harmony harmony)
    {
        int highlight = (int)Hotkey.Highlight;
        var found = typeof(eg0).GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(m => m.GetMethodBody() != null)
            .Select(m => new { Method = m, Reads = Count(PatchProcessor.GetOriginalInstructions(m).ToList(), highlight) })
            .Where(x => x.Reads > 0).ToList();
        int total = found.Sum(x => x.Reads);
        if (total != Sites) throw new InvalidOperationException("Highlight key reads in eg0: found " + total + ", expected " + Sites);
        foreach (var x in found) harmony.Patch(x.Method, transpiler: new HarmonyMethod(typeof(Highlight).GetMethod("Reads", BindingFlags.Static | BindingFlags.NonPublic)));
    }
    static int Count(List<CodeInstruction> list, int highlight) { int n = 0; for (int k = 2; k < list.Count; k++) if (IsRead(list, k, highlight)) n++; return n; }
    // After each Highlight read: HighlightHooks.Held(down). (Other transpilers on these methods, CreatureOutline's
    // Reverse among them, are after the Reverse Highlight read: none sits between IsKeyDown and this call.)
    static IEnumerable<CodeInstruction> Reads(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList();
        int highlight = (int)Hotkey.Highlight;
        var held = typeof(HighlightHooks).GetMethod("Held", BindingFlags.Static | BindingFlags.Public);
        for (int k = list.Count - 1; k >= 2; k--) if (IsRead(list, k, highlight)) list.Insert(k + 1, new CodeInstruction(OpCodes.Call, held));
        return list;
    }
}
}

namespace UnderRailWorks.Internal
{
// The point the game calls (Highlight's transpiler on eg0): after the game read the Highlight key held.
public static class HighlightHooks
{
    // The game's value, or true while a mod requests highlighting (only asked when the key isn't held).
    public static bool Held(bool down) { return down || Highlight.Requested(); }
}
}
