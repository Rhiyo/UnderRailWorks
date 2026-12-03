// The engine fixes' hooks that are Harmony patches made at the start (FixStartup.Run, before the mods), instead of Cecil
// hooks in the patched game (moved from src/Installer/Installer.cs in Dec 2026; docs/internal/hooks.md has both
// lists). Each makes the same change the Cecil hook made, at the same place, calling the same function: call sites
// become transpilers (an instruction replaced or a call inserted, the labels left where Cecil left them), calls at a
// method's start or end become prefixes and postfixes.
//
// What stays in the launcher's Cecil patches, and why: the loader hook (FixStartup.Run) and the game object's
// constructor (FrameRate, WindowIcon: enu's constructor is 8 bytes of IL inside Main, which is already running and
// compiled when Harmony could patch it); and the 64-bit layer (FNA, SFML, Steam, Galaxy, the window, saves' type names).
//
// Small methods and the JIT's inlining (measured Dec 2 2026, .NET 10.0.14 under Proton; UnderRailWorks.md has the
// numbers): the resolution table (efw.a, 91 and 12 bytes of IL), cnt's 35-byte constructor, aw9's open/close (aw9.b 97
// bytes), the screen size (tb.k0/k4, 43/28), cp9.a / bc2.w3 (SpriteBatch.Begin, 38/29), daj.iz (87), the per-layer
// a7m.a (93) and a7m.b's tile step (100) were Cecil hooks until then, for fear the JIT would inline them into their
// callers and a Harmony patch would silently not run. Harmony (MonoMod) marks every method it patches NoInline
// (MethodDesc flag), so the JIT refuses to inline it ("noinline per IL/cached result") at every later compile, tier 1
// and OSR included: with a probe counting every call of each patched method against the Cecil hook inside it over a
// 6-minute session (options, 40 dropdown toggles, a load, a zone change, the keyhole on, 4.3 million layer draws,
// 800 forced calls of the cold ones), the counts matched for every call made from code compiled after the patch.
// The one way a call is missed: code compiled with the method inlined BEFORE it was patched. Game code compiled by
// the JIT before FixStartup.Run is only Main (tier 0, which never inlines), but every Harmony patch compiles its
// replacement method fully optimised at once, inlining small game methods it calls that aren't patched yet (measured:
// Works' t1.h, dka.b, a7m.vo, euz.iv replacements had inlined efw.a, cp9.a, a7m.a when a later patch tried to hook
// them). So the order below matters: the patches on small methods come first (Resolution, Dropdowns, the start of
// Display, the start of World drawing), the patches on their callers after them, and the mods' patches after all of
// Works' (ModLoader.Init). A patch on a caller made later rebuilds that caller's replacement, so only its last patch's
// moment counts. Re-measure when the bundled .NET runtime changes (MonoMod writes the flag into the runtime's
// MethodDesc at a fixed offset).
//
// Each group is all or nothing: a patch that fails (a game build whose code moved: each transpiler checks it finds
// exactly what the Cecil patch's Expect counted) takes the group's other patches off again and switches its fix off,
// so the game behaves as the stock game there instead of half fixed (the interface scale's mouse unmapped while its
// drawing is mapped). The player is told on the main menu (WorksHealth), as for Works' other parts.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TimelapseVertigo.Common.Settings;
using UnderRailWorks;

namespace UnderRailWorks.Internal
{

static class EngineFixHooks
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    // FixStartup.Run, after the version check and before the mods: every method patched here runs only later (the
    // game object, its screens and drawing are made after Main's first line).
    internal static void Install()
    {
        if (PatchInventory.Off) return;     // test copies only (passthrough.sh's run without patches): UiHooks logs it
        // Small methods first, then their callers (see the top of this file: a caller's replacement compiled before a
        // small method it calls is patched has that method inlined, unhooked).
        Group("resolution list", "UnderRailWorks.Fixes.Resolution", InstallResolution, () => FixSettings.ResolutionHooksFailed = true);
        Group("dropdown scrolling", "UnderRailWorks.Fixes.Dropdowns", InstallDropdowns, null);
        Group("interface scale and zoom", "UnderRailWorks.Fixes.Display", InstallDisplay, () => FixSettings.DisplayHooksFailed = true);
        Group("world drawing", "UnderRailWorks.WorldDraw", InstallWorldDraw, null);
        Group("Options tab", "UnderRailWorks.Fixes.Options", InstallOptions, null);
        Group("save screenshots", "UnderRailWorks.Fixes.Screenshot", h => h.Patch(Method(TbType, "Draw", typeof(GameTime)), transpiler: Hook("ScreenshotDraw")), null);
    }

    static void Group(string what, string id, Action<Harmony> install, Action off)
    {
        var harmony = new Harmony(id);
        try
        {
            // Testing: WORKS_FAIL_GROUP=<name> makes that group fail, as a game update that moved it would (as UiHooks).
            if (what == Environment.GetEnvironmentVariable("WORKS_FAIL_GROUP")) throw new MissingMethodException("WORKS_FAIL_GROUP");
            install(harmony);
        }
        catch (Exception ex)
        {
            try { harmony.UnpatchAll(id); } catch (Exception ex2) { Log.Warn("UnderRailWorks: taking the " + what + " hooks off again failed: " + ex2.Message); }
            if (off != null) off();
            WorksHealth.Fail(what);
            Log.Error("UnderRailWorks: " + what + " hooks failed, so that fix is off (the game's own behaviour): " + ex);
        }
    }

    static readonly Type TbType = typeof(ci3).Assembly.GetType("tb");     // by name: it derives from XNA's Game (CS0012 here)

    static MethodInfo Method(Type type, string name, params Type[] parameters)
    {
        var m = type.GetMethod(name, Any, null, parameters, null);
        if (m == null) throw new MissingMethodException(type.Name + "." + name + "(" + string.Join(", ", parameters.Select(p => p.Name).ToArray()) + ")");
        return m;
    }

    static HarmonyMethod Hook(string name) { return new HarmonyMethod(typeof(EngineFixHooks).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)); }
    static MethodInfo Fix(Type type, string name) { var m = type.GetMethod(name, BindingFlags.Static | BindingFlags.Public); if (m == null) throw new MissingMethodException(type.Name + "." + name); return m; }

    // Each patch point must find what the stock game has (as the Cecil patching's Expect does), or the group fails.
    static void Expect(string what, int found, int expected)
    {
        if (found != expected) throw new InvalidOperationException(what + ": found " + found + ", expected " + expected);
    }

    static bool Calls(CodeInstruction i, Type type, string name, int parameters = -1)
    {
        var m = i.operand as MethodBase;
        return m != null && (i.opcode == OpCodes.Call || i.opcode == OpCodes.Callvirt || i.opcode == OpCodes.Newobj)
            && m.DeclaringType == type && m.Name == name && (parameters < 0 || m.GetParameters().Length == parameters);
    }

    // ---- Resolution (DisplayModes.cs): the game's display-mode table efw (its list and lookup), egd's label, and the
    // resolution field of the video settings cnt on its way in and out of config.dat. One group: a config.dat written
    // without Save while the table has the monitor's extra modes would hold a value the stock game can't read.
    static readonly FieldInfo ResolutionField = typeof(cnt).GetField("a");     // cnt.a also names a method
    static FieldInfo ModeTable()
    {
        var table = typeof(efw).GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Where(f => f.FieldType == typeof(Dictionary<DisplayResolution, egd>)).ToList();
        Expect("display mode tables", table.Count, 1);
        return table[0];
    }
    static void InstallResolution(Harmony h)
    {
        if (ResolutionField == null || ResolutionField.FieldType != typeof(DisplayResolution)) throw new MissingFieldException("cnt.a (DisplayResolution)");
        h.Patch(Method(typeof(efw), "a"), transpiler: Hook("ModeList"));
        h.Patch(Method(typeof(efw), "a", typeof(DisplayResolution)), transpiler: Hook("ModeGet"));
        h.Patch(Method(typeof(egd), "ToString"), transpiler: Hook("ModeLabel"));
        h.Patch(typeof(cnt).GetConstructor(Type.EmptyTypes), transpiler: Hook("SettingsMade"));
        var read = typeof(cnt).GetConstructor(Any, null, new[] { typeof(System.Runtime.Serialization.SerializationInfo), typeof(System.Runtime.Serialization.StreamingContext) }, null);
        if (read == null) throw new MissingMethodException("cnt(SerializationInfo, StreamingContext)");
        h.Patch(read, transpiler: Hook("SettingsRead"));
        h.Patch(Method(typeof(cnt), "GetObjectData", typeof(System.Runtime.Serialization.SerializationInfo), typeof(System.Runtime.Serialization.StreamingContext)), transpiler: Hook("SettingsWritten"));
    }

    // efw.a(): the whole body  ->  return UnderrailDisplayModes.List(efw's table).
    static IEnumerable<CodeInstruction> ModeList(IEnumerable<CodeInstruction> code)
    {
        return new[] { new CodeInstruction(OpCodes.Ldsfld, ModeTable()), new CodeInstruction(OpCodes.Call, Fix(typeof(UnderrailDisplayModes), "List")), new CodeInstruction(OpCodes.Ret) };
    }
    // efw.a(DisplayResolution): the whole body  ->  return UnderrailDisplayModes.Get(efw's table, key).
    static IEnumerable<CodeInstruction> ModeGet(IEnumerable<CodeInstruction> code)
    {
        return new[] { new CodeInstruction(OpCodes.Ldsfld, ModeTable()), new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Call, Fix(typeof(UnderrailDisplayModes), "Get")), new CodeInstruction(OpCodes.Ret) };
    }
    // egd.ToString(): the whole body  ->  return UnderrailDisplayModes.Label(this).
    static IEnumerable<CodeInstruction> ModeLabel(IEnumerable<CodeInstruction> code)
    {
        return new[] { new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Call, Fix(typeof(UnderrailDisplayModes), "Label")), new CodeInstruction(OpCodes.Ret) };
    }

    // cnt's constructors: stfld cnt.a  ->  call ResolutionStore.Load (after unbox.any: VS:R read from config.dat) or
    // Default (the field's initial value, also on every copy of the settings); stfld cnt.a.
    static int ResolutionSets(List<CodeInstruction> list, out int loads)
    {
        int n = 0; loads = 0;
        for (int k = 0; k < list.Count; k++)
        {
            if (list[k].opcode != OpCodes.Stfld || !Equals(list[k].operand, ResolutionField)) continue;
            bool fromConfig = k > 0 && list[k - 1].opcode == OpCodes.Unbox_Any;
            list.Insert(k, new CodeInstruction(OpCodes.Call, Fix(typeof(ResolutionStore), fromConfig ? "Load" : "Default")));
            k++; n++; if (fromConfig) loads++;
        }
        return n;
    }
    static IEnumerable<CodeInstruction> SettingsMade(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList(); int loads;
        Expect("video settings resolution defaults", ResolutionSets(list, out loads), 1);
        Expect("video settings resolution reads in cnt()", loads, 0);
        return list;
    }
    static IEnumerable<CodeInstruction> SettingsRead(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList(); int loads;
        Expect("config.dat resolution sets", ResolutionSets(list, out loads), 2);
        Expect("config.dat resolution reads", loads, 1);
        return list;
    }
    // cnt.GetObjectData: ldfld cnt.a  ->  ldfld cnt.a; call ResolutionStore.Save (the value config.dat gets).
    static IEnumerable<CodeInstruction> SettingsWritten(IEnumerable<CodeInstruction> code)
    {
        var list = new List<CodeInstruction>();
        int n = 0;
        foreach (var i in code)
        {
            list.Add(i);
            if (i.opcode == OpCodes.Ldfld && Equals(i.operand, ResolutionField)) { list.Add(new CodeInstruction(OpCodes.Call, Fix(typeof(ResolutionStore), "Save"))); n++; }
        }
        Expect("config.dat resolution writes", n, 1);
        return list;
    }

    // ---- Dropdowns (DisplayModes.cs, UnderrailDropdownScroll): at every return of aw9.a() (open) and aw9.b() (close),
    // Opened(this) / Closed(this). The return becomes ldarg.0 (keeping its labels: branches to it reach the call),
    // then the call and a new return.
    static void InstallDropdowns(Harmony h)
    {
        h.Patch(Method(typeof(aw9), "a"), transpiler: Hook("DropdownOpened"));
        h.Patch(Method(typeof(aw9), "b"), transpiler: Hook("DropdownClosed"));
    }
    static List<CodeInstruction> AtReturns(IEnumerable<CodeInstruction> code, Func<CodeInstruction[]> then, out int n)
    {
        var list = new List<CodeInstruction>();
        n = 0;
        foreach (var i in code)
        {
            if (i.opcode != OpCodes.Ret) { list.Add(i); continue; }
            i.opcode = OpCodes.Ldarg_0; i.operand = null;
            list.Add(i); list.AddRange(then()); list.Add(new CodeInstruction(OpCodes.Ret));
            n++;
        }
        return list;
    }
    static IEnumerable<CodeInstruction> DropdownOpened(IEnumerable<CodeInstruction> code)
    {
        int n; var list = AtReturns(code, () => new[] { new CodeInstruction(OpCodes.Call, Fix(typeof(UnderrailDropdownScroll), "Opened")) }, out n);
        if (n == 0) throw new InvalidOperationException("aw9.a(): no return");
        return list;
    }
    static IEnumerable<CodeInstruction> DropdownClosed(IEnumerable<CodeInstruction> code)
    {
        int n; var list = AtReturns(code, () => new[] { new CodeInstruction(OpCodes.Call, Fix(typeof(UnderrailDropdownScroll), "Closed")) }, out n);
        if (n == 0) throw new InvalidOperationException("aw9.b(): no return");
        return list;
    }

    // ---- World drawing (WorldDrawHooks.cs: WorldDraw's events, Outlines; Wall Vision and other mods draw through them).
    // One group: a pass that starts a split picture (Drawn, DrawLayer) and never reaches WorldDone would leave the
    // screen half drawn, so all or none. Off, WorldDraw's events don't run (WorksMod.Unavailable names "world drawing").
    static void InstallWorldDraw(Harmony h)
    {
        // First the per-layer a7m.a(cp9, a2f, bool, bkx) and the tile step's caller: a7m.b(cp9) and a7m.vo call them.
        h.Patch(Method(typeof(a7m), "a", typeof(cp9), typeof(a2f), typeof(bool), typeof(bkx)), transpiler: Hook("LayerDraw"));
        h.Patch(Caller("tile extras calls", typeof(a7m), IsTileStep), transpiler: Hook("TileStep"));
        h.Patch(Method(typeof(a7m), "b", typeof(cp9)), transpiler: Hook("ShaderPass"));
        h.Patch(Caller("world pass target resets", typeof(a7m), IsWorldReset), transpiler: Hook("WorldPass"));
        h.Patch(OutlineBuilder(), transpiler: Hook("CreatureOutline"));
    }

    // The one method of type whose code has exactly one instruction that is (Expect counts them over all its methods).
    static MethodInfo Caller(string what, Type type, Func<List<CodeInstruction>, int, bool> isSite)
    {
        var found = new List<MethodInfo>(); int n = 0;
        foreach (var m in type.GetMethods(Any | BindingFlags.DeclaredOnly))
        {
            if (m.GetMethodBody() == null) continue;
            var list = PatchProcessor.GetOriginalInstructions(m).ToList();
            int here = Enumerable.Range(0, list.Count).Count(k => isSite(list, k));
            if (here > 0) { found.Add(m); n += here; }
        }
        Expect(what, n, 1);
        return found[0];
    }
    static int Sites(List<CodeInstruction> list, Func<List<CodeInstruction>, int, bool> isSite) { return Enumerable.Range(0, list.Count).Count(k => isSite(list, k)); }

    // a7m.b(cp9, ak1): what a7m draws over each tile right after its floor, not as layers (the tile overlay's ob.w7,
    // the cgr tile renderers).
    static bool IsTileStep(List<CodeInstruction> list, int k)
    {
        var m = list[k].operand as MethodInfo;
        if (m == null || (list[k].opcode != OpCodes.Call && list[k].opcode != OpCodes.Callvirt) || m.DeclaringType != typeof(a7m) || m.Name != "b" || m.ReturnType != typeof(void)) return false;
        var ps = m.GetParameters();
        return ps.Length == 2 && ps[0].ParameterType == typeof(cp9) && ps[1].ParameterType == typeof(ak1);
    }
    // The world pass's GraphicsDevice.SetRenderTarget(null) after its loop: ldarg <context>; ldfld cp9.c; ldnull; call.
    static bool IsWorldReset(List<CodeInstruction> list, int k)
    {
        var m = list[k].operand as MethodInfo; var f = k >= 2 ? list[k - 2].operand as FieldInfo : null;
        return m != null && m.Name == "SetRenderTarget" && k >= 3 && list[k - 1].opcode == OpCodes.Ldnull
            && list[k - 2].opcode == OpCodes.Ldfld && f != null && f.Name == "c" && f.DeclaringType == typeof(cp9);
    }
    static bool IsLdarg(CodeInstruction i)
    {
        return i.opcode == OpCodes.Ldarg_0 || i.opcode == OpCodes.Ldarg_1 || i.opcode == OpCodes.Ldarg_2 || i.opcode == OpCodes.Ldarg_3 || i.opcode == OpCodes.Ldarg_S || i.opcode == OpCodes.Ldarg;
    }
    static CodeInstruction Copy(CodeInstruction i) { return new CodeInstruction(i.opcode, i.operand); }

    // a7m.a(cp9, a2f, bool, bkx), each world layer: first WorldDrawHooks.Drawn(this, context, layer, shaderPass)
    // (the method's first instruction keeps its labels), and its a2f.f3(cp9, bkx) call -> WorldDrawHooks.DrawLayer.
    static IEnumerable<CodeInstruction> LayerDraw(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList();
        int n = 0;
        foreach (var i in list)
            if (i.opcode == OpCodes.Callvirt && Calls(i, typeof(a2f), "f3")) { i.opcode = OpCodes.Call; i.operand = Fix(typeof(WorldDrawHooks), "DrawLayer"); n++; }
        Expect("layer draw calls", n, 1);
        list.InsertRange(0, new[] { new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldarg_1), new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Ldarg_3), new CodeInstruction(OpCodes.Call, Fix(typeof(WorldDrawHooks), "Drawn")) });
        return list;
    }

    // The tile step's call a7m.b(cp9, ak1) -> WorldDrawHooks.TileExtras(view, context, tile) (the same stack).
    static IEnumerable<CodeInstruction> TileStep(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList();
        int n = 0;
        for (int k = 0; k < list.Count; k++)
            if (IsTileStep(list, k)) { list[k].opcode = OpCodes.Call; list[k].operand = Fix(typeof(WorldDrawHooks), "TileExtras"); n++; }
        Expect("tile extras calls", n, 1);
        return list;
    }

    // a7m.b(cp9), the shader pass (outlines): WorldDrawHooks.BeforePass(this) first (the first instruction keeps its
    // labels), AfterPass(this, context) at every return.
    static IEnumerable<CodeInstruction> ShaderPass(IEnumerable<CodeInstruction> code)
    {
        int n; var list = AtReturns(code, () => new[] { new CodeInstruction(OpCodes.Ldarg_1), new CodeInstruction(OpCodes.Call, Fix(typeof(WorldDrawHooks), "AfterPass")) }, out n);
        if (n == 0) throw new InvalidOperationException("a7m.b(cp9): no return");
        list.InsertRange(0, new[] { new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Call, Fix(typeof(WorldDrawHooks), "BeforePass")) });
        return list;
    }

    // The world pass (a7m.vo): after its first cp9.a() (ends the batch before the world batch begins)
    // WorldDrawHooks.WorldStarting(this, context); before the SetRenderTarget(null) after the loop (its context load
    // keeps its labels) WorldDrawHooks.WorldDone(this, context).
    static IEnumerable<CodeInstruction> WorldPass(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList();
        var resets = Enumerable.Range(0, list.Count).Where(k => IsWorldReset(list, k)).ToList();
        Expect("world pass target resets", resets.Count, 1);
        int load = resets[0] - 3;
        if (!IsLdarg(list[load])) throw new InvalidOperationException("world pass target reset: no context load");
        int end = list.FindIndex(i => { var m = i.operand as MethodInfo; return m != null && (i.opcode == OpCodes.Call || i.opcode == OpCodes.Callvirt)
            && m.DeclaringType == typeof(cp9) && m.Name == "a" && m.GetParameters().Length == 0 && m.ReturnType == typeof(void); });
        if (end < 1 || !IsLdarg(list[end - 1]) || end > load) throw new InvalidOperationException("world pass start");
        list.InsertRange(load, new[] { new CodeInstruction(OpCodes.Ldarg_0), Copy(list[load]), new CodeInstruction(OpCodes.Call, Fix(typeof(WorldDrawHooks), "WorldDone")) });
        list.InsertRange(end + 1, new[] { new CodeInstruction(OpCodes.Ldarg_0), Copy(list[end - 1]), new CodeInstruction(OpCodes.Call, Fix(typeof(WorldDrawHooks), "WorldStarting")) });
        return list;
    }

    // eg0's creature outline builder (the method with ldstr "Outline"): the view's input check (ldfld mv.w) before the
    // outline is made through WorldDrawHooks.Interactive, the reverse-highlight key check (IsKeyDown(d1o.a(Hotkey
    // .ReverseHighlight))) through Reverse, and the outline's bym.a(a2f) after it -> WorldDrawHooks.Add.
    static MethodInfo OutlineBuilder()
    {
        var found = typeof(eg0).GetMethods(Any | BindingFlags.DeclaredOnly).Where(m => m.GetMethodBody() != null
            && PatchProcessor.GetOriginalInstructions(m).Any(i => i.opcode == OpCodes.Ldstr && (string)i.operand == "Outline")).ToList();
        Expect("creature outline builders", found.Count, 1);
        return found[0];
    }
    static IEnumerable<CodeInstruction> CreatureOutline(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList();
        int reverse = (int)Enum.Parse(typeof(Hotkey), "ReverseHighlight");
        var keyChecks = Enumerable.Range(2, Math.Max(0, list.Count - 2)).Where(k =>
        {
            var m = list[k].operand as MethodInfo; var key = list[k - 1].operand as MethodInfo;
            return m != null && m.Name == "IsKeyDown" && key != null && key.DeclaringType == typeof(d1o) && list[k - 2].LoadsConstant(reverse);
        }).ToList();
        Expect("outline reverse-highlight checks", keyChecks.Count, 1);
        int name = list.FindIndex(i => i.opcode == OpCodes.Ldstr && (string)i.operand == "Outline");
        int input = name;
        while (input >= 0 && !(list[input].opcode == OpCodes.Ldfld && list[input].operand is FieldInfo && ((FieldInfo)list[input].operand).Name == "w" && ((FieldInfo)list[input].operand).DeclaringType == typeof(mv))) input--;
        if (input < 0) throw new InvalidOperationException("outline input check");
        int add = keyChecks[0] + 1;
        while (add < list.Count && !IsLayerAdd(list[add])) add++;
        if (add >= list.Count) throw new InvalidOperationException("outline layer add");
        list[add].opcode = OpCodes.Call; list[add].operand = Fix(typeof(WorldDrawHooks), "Add");
        list.Insert(keyChecks[0] + 1, new CodeInstruction(OpCodes.Call, Fix(typeof(WorldDrawHooks), "Reverse")));
        if (input > keyChecks[0]) throw new InvalidOperationException("outline input check after the key check");
        list.Insert(input + 1, new CodeInstruction(OpCodes.Call, Fix(typeof(WorldDrawHooks), "Interactive")));
        return list;
    }
    static bool IsLayerAdd(CodeInstruction i)
    {
        var m = i.operand as MethodInfo;
        if (m == null || (i.opcode != OpCodes.Call && i.opcode != OpCodes.Callvirt) || m.DeclaringType != typeof(bym) || m.Name != "a" || m.ReturnType != typeof(void)) return false;
        var ps = m.GetParameters();
        return ps.Length == 1 && ps[0].ParameterType == typeof(a2f);
    }

    // ---- Options: the Works tab (end of t1.h), saved with Accept (end of t1.d), applied once the game has applied
    // its own options (end of d6f.a(ls)).
    static void InstallOptions(Harmony h)
    {
        h.Patch(Method(typeof(t1), "h"), postfix: Hook("OptionsBuilt"));
        h.Patch(Method(typeof(t1), "d"), postfix: Hook("OptionsAccepted"));
        h.Patch(Method(typeof(cnk).Assembly.GetType("d6f", true), "a", typeof(ls)), postfix: Hook("OptionsApplied"));     // d6f is internal: by name
    }
    static void OptionsBuilt(t1 __instance) { UnderrailOptions.AddTab(__instance); }
    static void OptionsAccepted(t1 __instance) { UnderrailOptions.Save(__instance); }
    static void OptionsApplied() { UnderrailOptions.Applied(); }

    // ---- Interface scale, insets and zoom (UiScale.cs, DisplayModes.cs). One group: the zoom is divided by the
    // interface scale, so neither may run without the other.
    static void InstallDisplay(Harmony h)
    {
        // First the small methods the rest of the group's methods call (cp9.a(RasterizerState) is called by tb.Draw,
        // euz.iv, bg1.iv, by8.a, a7m.vo and a7m.b(cp9), all patched below or by World drawing).
        // The screen size the interface is laid out for: bef.k0 (back buffer) / k4 (requested), tb's, through Virtual.
        h.Patch(Method(TbType, "k0"), transpiler: Hook("ScreenSize"));
        h.Patch(Method(TbType, "k4"), transpiler: Hook("ScreenSize"));
        // SpriteBatch.Begin in cp9.a(RasterizerState) and bc2.w3: Begin5 / Begin6 (the UI-to-pixel transform).
        h.Patch(Method(typeof(cp9), "a", typeof(RasterizerState)), transpiler: Hook("BeginFive"));
        h.Patch(Method(typeof(bc2), "w3", typeof(SpriteSortMode), typeof(BlendState), typeof(SamplerState), typeof(DepthStencilState), typeof(RasterizerState), typeof(Effect)), transpiler: Hook("BeginSix"));
        // The world batch's projection (MatrixTransform in UrGenericSpriteBatchBase<b04, dyj>, drl's base: the
        // game's only instantiation, of value types, so its code is its own) through HalfPixelFix.Projection (the
        // Direct3D 9 half-pixel offset taken out) and Transform.
        h.Patch(ProjectionMethod(), transpiler: Hook("Projection"));
        // daj.iz (the in-game surface's mouse bounds): the whole screen, inset margins included (InScreen).
        h.Patch(Method(typeof(daj), "iz", typeof(MouseState)), transpiler: Hook("SurfaceBounds"));

        // Zoom: dka.b(e6d) sets the camera's limits every frame, ud(1f) minimum, uf(2f) and uf(3f) maximum.
        h.Patch(Method(typeof(dka), "b", typeof(e6d)), transpiler: Hook("ZoomLimits"));
        // The zoom label (b5r.iv shows aq8() * 100 %), SHIFT+wheel (mv.it: an9().uo(notches * step)), the zoom buttons
        // (ci3.c / ci3.b: aq9(aq8() -/+ 0.25f)).
        h.Patch(Method(typeof(b5r), "iv", typeof(e6d), typeof(cp9)), transpiler: Hook("ZoomLabel"));
        h.Patch(Method(typeof(mv), "it", typeof(object), typeof(b25)), transpiler: Hook("ZoomWheel"));
        h.Patch(Method(typeof(ci3), "c", typeof(object), typeof(b25)), transpiler: Hook("ZoomButton"));
        h.Patch(Method(typeof(ci3), "b", typeof(object), typeof(b25)), transpiler: Hook("ZoomButton"));

        // The mouse in UI coordinates: the game's 7 Mouse.GetState() calls (tb.Draw's two are in its transpiler below).
        h.Patch(Method(TbType, "Update", typeof(GameTime)), transpiler: Hook("MouseOne"));
        h.Patch(Method(typeof(zj), "yf", typeof(euz)), transpiler: Hook("MouseOne"));
        h.Patch(Method(typeof(dm1), "yf", typeof(euz)), transpiler: Hook("MouseOne"));
        h.Patch(Method(typeof(c9p), "yf", typeof(euz)), transpiler: Hook("MouseOne"));
        h.Patch(Method(typeof(dka), "a", typeof(object), typeof(a3x)), transpiler: Hook("MouseOne"));
        // tb.Draw: the loading screen's size reads (PreferredBackBufferWidth/Height) and its two mouse reads.
        h.Patch(Method(TbType, "Draw", typeof(GameTime)), transpiler: Hook("DrawSizes"));
        // Clip rectangles, in UI coordinates for the game and pixels for the device: 11 reads and writes.
        h.Patch(Method(typeof(euz), "iv", typeof(e6d), typeof(cp9)), transpiler: Hook("ScissorThree"));
        h.Patch(Method(typeof(a7m), "vo", typeof(e6d), typeof(cp9)), transpiler: Hook("ScissorThree"));
        h.Patch(Method(typeof(a7m), "b", typeof(cp9)), transpiler: Hook("ScissorThree"));
        h.Patch(Method(typeof(by8), "a", typeof(cp9), typeof(a2f), typeof(bkx)), transpiler: Hook("ScissorTwo"));

        // The cursor warp bso.abb(Point) is given UI coordinates (ToScreen).
        h.Patch(Method(typeof(bso), "abb", typeof(Point)), prefix: Hook("CursorWarp"));
        // Insets: ci3.a() sizes the world view (FullScreen), ci3.iv's screen shake moves it (WorldLocation(Get)),
        // a7m.b(x, y)'s floor position (FloorOrigin), d0p's full-screen dim (DimRect), menu backgrounds (czo.a:
        // BackgroundSize / BackgroundPlace; bg1.iv's picture rectangle: BackgroundDraw).
        h.Patch(Method(typeof(ci3), "a"), transpiler: Hook("WorldSizing"));
        h.Patch(Method(typeof(ci3), "iv", typeof(e6d), typeof(cp9)), transpiler: Hook("WorldShake"));
        h.Patch(Method(typeof(a7m), "b", typeof(int), typeof(int)), transpiler: Hook("FloorPosition"));
        h.Patch(Method(typeof(d0p), "a", typeof(cp9), typeof(Color), typeof(Rectangle), typeof(bool), typeof(bool)), prefix: Hook("Dim"));
        h.Patch(Method(typeof(czo), "a", typeof(esj)), prefix: Hook("BackgroundStart"), postfix: Hook("BackgroundEnd"));
        h.Patch(Method(typeof(bg1), "iv", typeof(e6d), typeof(cp9)), transpiler: Hook("BackgroundRectangle"));
    }

    // tb.k0 / tb.k4: before the return, through UiScaleFix.Virtual (the size the interface is laid out for).
    static IEnumerable<CodeInstruction> ScreenSize(IEnumerable<CodeInstruction> code)
    {
        var list = new List<CodeInstruction>();
        int n = 0;
        foreach (var i in code)
        {
            if (i.opcode == OpCodes.Ret) { list.Add(new CodeInstruction(OpCodes.Call, Fix(typeof(UiScaleFix), "Virtual"))); n++; }
            list.Add(i);
        }
        Expect("screen size returns", n, 1);
        return list;
    }

    // SpriteBatch.Begin(5 or 6 arguments)  ->  UiScaleFix.Begin5 / Begin6 (the batch and the same arguments).
    static int Begins(List<CodeInstruction> list, int parameters, string hook)
    {
        int n = 0;
        foreach (var i in list)
            if (Calls(i, typeof(SpriteBatch), "Begin", parameters)) { i.opcode = OpCodes.Call; i.operand = Fix(typeof(UiScaleFix), hook); n++; }
        return n;
    }
    static IEnumerable<CodeInstruction> BeginFive(IEnumerable<CodeInstruction> code) { var list = code.ToList(); Expect("SpriteBatch.Begin calls in cp9.a", Begins(list, 5, "Begin5"), 1); return list; }
    static IEnumerable<CodeInstruction> BeginSix(IEnumerable<CodeInstruction> code) { var list = code.ToList(); Expect("SpriteBatch.Begin calls in bc2.w3", Begins(list, 6, "Begin6"), 1); return list; }

    // The world batch's projection: ldfld <Matrix field>; callvirt EffectParameter.SetValue(Matrix)  ->  ldfld; call
    // HalfPixelFix.Projection; call Transform; callvirt SetValue (the dither matrix is a local, not a field). Found by
    // that pattern in the methods of drl's base type (the generic UrGenericSpriteBatchBase<b04, dyj>): exactly one.
    // The matrix field is the game's cached pixel-to-clip projection, made when the viewport's size changes:
    // M11 = 2/W, M22 = -2/H, M41 = -1, M42 = 1, then M41 -= 1/W, M42 -= -1/H, Direct3D 9's half-pixel offset (half a
    // pixel up and left). HalfPixelFix.Projection puts M41/M42 back to -1/1 when HalfPixelFix is on, so that code
    // must be exactly the stock code: both translations set to -1 and 1 and each reduced by a local (HalfPixelOffsets).
    // The cached field is left as the game made it, so switching the setting applies at the next batch.
    static MethodInfo ProjectionMethod()
    {
        var found = typeof(drl).BaseType.GetMethods(Any | BindingFlags.DeclaredOnly).Where(m => m.GetMethodBody() != null && Projections(PatchProcessor.GetOriginalInstructions(m).ToList()).Count > 0).ToList();
        Expect("world batch projections", found.Sum(m => Projections(PatchProcessor.GetOriginalInstructions(m).ToList()).Count), 1);
        return found[0];
    }
    static List<int> Projections(List<CodeInstruction> list)
    {
        var at = new List<int>();
        for (int k = 1; k < list.Count; k++)
        {
            var m = list[k].operand as MethodInfo; var f = list[k - 1].operand as FieldInfo;
            if (m != null && m.Name == "SetValue" && m.DeclaringType == typeof(EffectParameter) && list[k - 1].opcode == OpCodes.Ldfld && f != null && f.FieldType == typeof(Matrix)) at.Add(k);
        }
        return at;
    }
    static IEnumerable<CodeInstruction> Projection(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList();
        var at = Projections(list);
        Expect("world batch projections", at.Count, 1);
        Expect("world batch half-pixel offsets", HalfPixelOffsets(list), 2);
        list.InsertRange(at[0], new[] { new CodeInstruction(OpCodes.Call, Fix(typeof(HalfPixelFix), "Projection")), new CodeInstruction(OpCodes.Call, Fix(typeof(UiScaleFix), "Transform")) });
        return list;
    }

    // The stock projection's translation: ldc.r4 -1; stfld Matrix.M41 (1 for M42), and later ldflda Matrix.M41; dup;
    // ldind.r4; ldloc <1/W>; sub; stind.r4 (M42 likewise, its local -1/H). Counts the translations that have both.
    static int HalfPixelOffsets(List<CodeInstruction> list)
    {
        int n = 0;
        foreach (var pair in new[] { new { Field = "M41", Start = -1f }, new { Field = "M42", Start = 1f } })
        {
            var field = typeof(Matrix).GetField(pair.Field);
            bool set = false, offset = false;
            for (int k = 1; k < list.Count; k++)
                if (list[k].opcode == OpCodes.Stfld && Equals(list[k].operand, field) && list[k - 1].opcode == OpCodes.Ldc_R4 && (float)list[k - 1].operand == pair.Start) set = true;
            for (int k = 0; k + 5 < list.Count; k++)
                if (list[k].opcode == OpCodes.Ldflda && Equals(list[k].operand, field) && list[k + 1].opcode == OpCodes.Dup && list[k + 2].opcode == OpCodes.Ldind_R4
                    && list[k + 3].IsLdloc() && list[k + 4].opcode == OpCodes.Sub && list[k + 5].opcode == OpCodes.Stind_R4) offset = true;
            if (set && offset) n++;
        }
        return n;
    }

    // daj.iz(MouseState): the whole body  ->  return UiScaleFix.InScreen(mouse).
    static IEnumerable<CodeInstruction> SurfaceBounds(IEnumerable<CodeInstruction> code)
    {
        return new[] { new CodeInstruction(OpCodes.Ldarg_1), new CodeInstruction(OpCodes.Call, Fix(typeof(UiScaleFix), "InScreen")), new CodeInstruction(OpCodes.Ret) };
    }

    // ldc.r4 n; call c5m.ud / c5m.uf  ->  call MinZoom() / MaxZoom(); call c5m.ud / c5m.uf
    static IEnumerable<CodeInstruction> ZoomLimits(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList();
        int n = 0;
        for (int k = 0; k + 1 < list.Count; k++)
        {
            if (list[k].opcode != OpCodes.Ldc_R4) continue;
            bool min = Calls(list[k + 1], typeof(c5m), "ud"), max = Calls(list[k + 1], typeof(c5m), "uf");
            if (!min && !max) continue;
            list[k].opcode = OpCodes.Call; list[k].operand = Fix(typeof(UnderrailDisplayModes), min ? "MinZoom" : "MaxZoom"); n++;
        }
        Expect("zoom limits", n, 3);
        return list;
    }

    // call aq8()  ->  call aq8(); call ShownZoom(float)
    static IEnumerable<CodeInstruction> ZoomLabel(IEnumerable<CodeInstruction> code)
    {
        var list = new List<CodeInstruction>();
        int n = 0;
        foreach (var i in code)
        {
            list.Add(i);
            var m = i.operand as MethodBase;
            if (m != null && m.Name == "aq8") { list.Add(new CodeInstruction(OpCodes.Call, Fix(typeof(UnderrailDisplayModes), "ShownZoom"))); n++; }
        }
        Expect("zoom label", n, 1);
        return list;
    }

    // call c5m.uo(step)  ->  call ZoomStep(float); call c5m.uo
    static IEnumerable<CodeInstruction> ZoomWheel(IEnumerable<CodeInstruction> code)
    {
        var list = new List<CodeInstruction>();
        int n = 0;
        foreach (var i in code)
        {
            if (Calls(i, typeof(c5m), "uo")) { list.Add(new CodeInstruction(OpCodes.Call, Fix(typeof(UnderrailDisplayModes), "ZoomStep"))); n++; }
            list.Add(i);
        }
        Expect("zoom wheel step", n, 1);
        return list;
    }

    // call aq8(); ldc.r4 0.25; add/sub  ->  call aq8(); ldc.r4 0.25; call ZoomStep(float); add/sub
    static IEnumerable<CodeInstruction> ZoomButton(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList();
        int n = 0;
        for (int k = 1; k + 1 < list.Count; k++)
        {
            var prev = list[k - 1].operand as MethodBase;
            if (list[k].opcode == OpCodes.Ldc_R4 && (float)list[k].operand == 0.25f && prev != null && prev.Name == "aq8"
                && (list[k + 1].opcode == OpCodes.Add || list[k + 1].opcode == OpCodes.Sub))
            {
                list.Insert(k + 1, new CodeInstruction(OpCodes.Call, Fix(typeof(UnderrailDisplayModes), "ZoomStep")));
                n++; k++;
            }
        }
        Expect("zoom button step", n, 1);
        return list;
    }

    // Mouse.GetState()  ->  UiScaleFix.GetMouse()
    static int Mice(List<CodeInstruction> list)
    {
        int n = 0;
        foreach (var i in list)
            if (Calls(i, typeof(Mouse), "GetState", 0)) { i.opcode = OpCodes.Call; i.operand = Fix(typeof(UiScaleFix), "GetMouse"); n++; }
        return n;
    }
    static IEnumerable<CodeInstruction> MouseOne(IEnumerable<CodeInstruction> code) { var list = code.ToList(); Expect("Mouse.GetState calls", Mice(list), 1); return list; }

    // GraphicsDevice.ScissorRectangle get / set  ->  UiScaleFix.GetScissor(device) / SetScissor(device, rectangle)
    static int Scissors(List<CodeInstruction> list)
    {
        int n = 0;
        foreach (var i in list)
        {
            bool get = Calls(i, typeof(GraphicsDevice), "get_ScissorRectangle"), set = Calls(i, typeof(GraphicsDevice), "set_ScissorRectangle");
            if (!get && !set) continue;
            i.opcode = OpCodes.Call; i.operand = Fix(typeof(UiScaleFix), get ? "GetScissor" : "SetScissor"); n++;
        }
        return n;
    }
    static IEnumerable<CodeInstruction> ScissorThree(IEnumerable<CodeInstruction> code) { var list = code.ToList(); Expect("scissor rectangle reads/writes", Scissors(list), 3); return list; }
    static IEnumerable<CodeInstruction> ScissorTwo(IEnumerable<CodeInstruction> code) { var list = code.ToList(); Expect("scissor rectangle reads/writes", Scissors(list), 2); return list; }

    // tb.Draw: PreferredBackBufferWidth/Height  ->  then VirtualWidth/Height(int); its two Mouse.GetState() -> GetMouse().
    static IEnumerable<CodeInstruction> DrawSizes(IEnumerable<CodeInstruction> code)
    {
        var list = new List<CodeInstruction>();
        int n = 0;
        foreach (var i in code)
        {
            list.Add(i);
            var m = i.operand as MethodBase;
            if (m != null && (m.Name == "get_PreferredBackBufferWidth" || m.Name == "get_PreferredBackBufferHeight"))
            {
                list.Add(new CodeInstruction(OpCodes.Call, Fix(typeof(UiScaleFix), m.Name.EndsWith("Width") ? "VirtualWidth" : "VirtualHeight")));
                n++;
            }
        }
        Expect("loading screen size reads", n, 2);
        Expect("Mouse.GetState calls in tb.Draw", Mice(list), 2);
        return list;
    }

    // bso.abb(Point): the point through ToScreen first.
    static void CursorWarp(ref Point __0) { __0 = UiScaleFix.ToScreen(__0); }

    // ci3.a(): a2x.c(m_t) (m_t the world view, an mv)  ->  UiScaleFix.FullScreen(m_t)
    static IEnumerable<CodeInstruction> WorldSizing(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList();
        int n = 0;
        for (int k = 1; k < list.Count; k++)
        {
            var field = list[k - 1].operand as FieldInfo;
            if (Calls(list[k], typeof(a2x), "c") && list[k - 1].opcode == OpCodes.Ldfld && field != null && field.FieldType == typeof(mv))
            {
                list[k].opcode = OpCodes.Call; list[k].operand = Fix(typeof(UiScaleFix), "FullScreen"); n++;
            }
        }
        Expect("world view sizing", n, 1);
        return list;
    }

    // ci3.iv: the world view's Location setter (2) and getter (1)  ->  WorldLocation / WorldLocationGet.
    static IEnumerable<CodeInstruction> WorldShake(IEnumerable<CodeInstruction> code)
    {
        var location = typeof(euz).GetProperty("Location");     // the accessors' names are scrambled (the setter is "g")
        string setter = location.GetSetMethod(true).Name, getter = location.GetGetMethod(true).Name;
        var list = code.ToList();
        int sets = 0, gets = 0;
        foreach (var i in list)
        {
            if (Calls(i, typeof(euz), setter, 1)) { i.opcode = OpCodes.Call; i.operand = Fix(typeof(UiScaleFix), "WorldLocation"); sets++; }
            else if (Calls(i, typeof(euz), getter, 0)) { i.opcode = OpCodes.Call; i.operand = Fix(typeof(UiScaleFix), "WorldLocationGet"); gets++; }
        }
        Expect("world view shake moves", sets, 2);
        Expect("world view shake check", gets, 1);
        return list;
    }

    // a7m.b(x, y): the view's at()  ->  UiScaleFix.FloorOrigin(view)
    static IEnumerable<CodeInstruction> FloorPosition(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList();
        int n = 0;
        foreach (var i in list)
        {
            var m = i.operand as MethodInfo;
            if (m != null && (i.opcode == OpCodes.Call || i.opcode == OpCodes.Callvirt) && m.Name == "at" && m.GetParameters().Length == 0)
            {
                i.opcode = OpCodes.Call; i.operand = Fix(typeof(UiScaleFix), "FloorOrigin"); n++;
            }
        }
        Expect("floor position at() reads", n, 1);
        return list;
    }

    // d0p.a(cp9, Color, Rectangle, bool, bool): the rectangle through DimRect first.
    static void Dim(ref Rectangle __2) { __2 = UiScaleFix.DimRect(__2); }

    // czo.a(esj) -> bg1: the size through BackgroundSize first, the background through BackgroundPlace after.
    static void BackgroundStart(ref esj __0) { __0 = UiScaleFix.BackgroundSize(__0); }
    static void BackgroundEnd(ref bg1 __result) { __result = UiScaleFix.BackgroundPlace(__result); }

    // bg1.iv: right after the first new Rectangle(x, y, w, h) (built in a local), BackgroundDraw(ref that local, this).
    static IEnumerable<CodeInstruction> BackgroundRectangle(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList();
        int ctor = list.FindIndex(i => { var c = i.operand as ConstructorInfo; return c != null && c.DeclaringType == typeof(Rectangle) && c.GetParameters().Length == 4; });
        if (ctor < 0) throw new InvalidOperationException("background draw rectangle not found");
        int local = ctor;
        while (local >= 0 && !((list[local].opcode == OpCodes.Ldloca || list[local].opcode == OpCodes.Ldloca_S) && IsRectangleLocal(list[local].operand))) local--;
        if (local < 0) throw new InvalidOperationException("background draw rectangle not found");
        list.InsertRange(ctor + 1, new[] {
            new CodeInstruction(list[local].opcode, list[local].operand),
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Call, Fix(typeof(UiScaleFix), "BackgroundDraw")) });
        return list;
    }
    static bool IsRectangleLocal(object operand)
    {
        var local = operand as LocalBuilder;
        return local != null && local.LocalType == typeof(Rectangle);
    }

    // ---- Save screenshots (Screenshot.cs), in tb.Draw: its two "> 2048" limits through Limit, the picture's
    // new RenderTarget2D(8 arguments) -> Target, and the picture stored in tb.x through Taken.
    static IEnumerable<CodeInstruction> ScreenshotDraw(IEnumerable<CodeInstruction> code)
    {
        var shotField = TbType.GetField("x", Any);
        if (shotField == null || shotField.FieldType != typeof(Texture2D)) throw new MissingFieldException("tb.x (Texture2D)");
        var list = new List<CodeInstruction>();
        int limits = 0, targets = 0, stores = 0;
        foreach (var i in code)
        {
            if (i.opcode == OpCodes.Stfld && Equals(i.operand, shotField)) { list.Add(new CodeInstruction(OpCodes.Call, Fix(typeof(SaveScreenshot), "Taken"))); stores++; }
            var c = i.operand as ConstructorInfo;
            if (i.opcode == OpCodes.Newobj && c != null && c.DeclaringType == typeof(RenderTarget2D) && c.GetParameters().Length == 8)
            {
                i.opcode = OpCodes.Call; i.operand = Fix(typeof(SaveScreenshot), "Target"); targets++;
            }
            list.Add(i);
            if (i.opcode == OpCodes.Ldc_I4 && i.operand is int && (int)i.operand == 2048) { list.Add(new CodeInstruction(OpCodes.Call, Fix(typeof(SaveScreenshot), "Limit"))); limits++; }
        }
        Expect("screenshot size limits", limits, 2);
        Expect("screenshot targets", targets, 1);
        Expect("screenshot stores", stores, 1);
        return list;
    }
}
}
