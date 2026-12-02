// UnderRailWorks: the game's lighting, and turning it down for mods that light the world themselves.
// How the game lights (measured, Nov 2026): every tile holds light stamps (ak1.d: one per light source reaching it, a
// colour and a kind: Absolute, Increment, Decrement); a tile's light is the area's starting light with its stamps
// applied, clamped between the area's minimal and maximal light (ak1.Lightning, aac.a). A thing's light is the
// average of its tiles'; each frame the world pass multiplies its layers' tint by it (a7m.a(b0b, bool) -> a7m.ir),
// only for things in sight (out of sight the remembered colour of the fog of war is used and left alone here).
using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// A light source as its light lands on the tiles (the game keeps no other position for it): where its light is
// centred, how far it reaches, its brightest colour.
public sealed class LightSource
{
    internal LightSource() { }
    // The game's id for the source (the key of its light stamps on the tiles).
    public Guid Id { get; internal set; }
    // Its map position (tiles): the light-weighted middle of what it lights.
    public Vector2 Center { get; internal set; }
    public float Radius { get; internal set; }         // tiles from Center to the farthest tile it lights
    // Its brightest stamp's colour.
    public Color Color { get; internal set; }
    public bool Darkens { get; internal set; }         // a Decrement light (shadow zones)
    // How many tiles its light reaches.
    public int Tiles { get; internal set; }
}

// The game's lighting: a tile's light, an area's light sources and limits, and turning it down for mods that light the
// world.
public static class Lights
{
    // How much of the game's own lighting is used for things in sight: 1 the game's, 0 none (everything at full light,
    // for a mod that lights the world itself, e.g. with LayerColor or a PostProcess effect). Every mod's request
    // multiplies (two mods at 0.5: 0.25), each clamped to 0-1; checked once per frame. Taken back with
    // Lights.RemoveGameLighting; a mod's requests go with it (reloaded or switched off). A strength that throws counts
    // as 1 for that frame and is reported as its mod's error; one that fails 10 frames in a row is switched off, as a
    // hook's handler is (the player is told). Intent-level: Works' own handler on
    // Lights.Modify (HookOrder.First, added while any request is there) applies it, so mods' Modify
    // handlers see the light after it.
    public static void GameLighting(WorksMod mod, Func<float> strength)
    {
        if (mod == null || strength == null) throw new ArgumentNullException(mod == null ? "mod" : "strength");
        requests.Add(mod, strength);
        Listen();
    }

    // Takes back a request given to Lights.GameLighting (the same delegate). Nothing happens if it isn't there.
    public static void RemoveGameLighting(WorksMod mod, Func<float> strength)
    {
        if (mod == null) throw new ArgumentNullException("mod");
        requests.Remove(strength);
        Listen();
    }

    // Low-level: the light one thing on the map is about to be drawn with (the world pass multiplies each of its
    // layers' tint by it), every frame for every thing drawn: a character, a wall piece, a floor tile.
    // Change light.Color to brighten, darken or tint that one thing (Color.White: full light). Every handler runs, in
    // load order, each on what the one before left. Out of sight (light.InSight false) the color is the fog of war's
    // remembered one. The argument is reused for every thing: don't keep it. A hot path: keep handlers cheap. Errors
    // follow the hooks' rule, counted per call: a handler that throws for every thing reaches the 10 failures in a row
    // that switch it off within its first frame (each reported as its mod's error); light.Color keeps what it held then.
    public static readonly Hook<Action<ObjectLight>> Modify = new Hook<Action<ObjectLight>>("Lights.Modify");
    // The strength in use this frame (1 without requests).
    public static float GameStrength { get { return strength; } }

    // The game's light on a tile of an area (the result of its sources, the colour things there are multiplied by);
    // null outside the area.
    public static Color? At(Area area, int x, int y)
    {
        if (area == null || x < 0 || y < 0 || x >= area.Width || y >= area.Height) return null;
        var t = Areas.Tile(area.Game, x, y);
        return t == null ? (Color?)null : t.Lightning;
    }
    // The area's light where no source reaches (white for a null area).
    public static Color Ambient(Area area) { return area == null ? Color.White : area.Game.StartingLightning; }
    // The darkest light the game lets any tile of the area have (black for a null area).
    public static Color Darkest(Area area) { return area == null ? Color.Black : area.Game.MinimalLightning; }
    // The brightest light the game lets any tile of the area have (white for a null area).
    public static Color Brightest(Area area) { return area == null ? Color.White : area.Game.MaximalLightning; }

    // The light sources of an area, from the stamps on its tiles (worked out again at most every half second per area;
    // a light switched off disappears from the list); empty for a null area.
    public static IList<LightSource> Sources(Area area)
    {
        if (area == null) return new LightSource[0];
        Cached c;
        if (cache.TryGetValue(area.Game, out c) && c.At.ElapsedMilliseconds < 500) return c.List;
        var list = Collect(area);
        cache.Remove(area.Game);
        cache.Add(area.Game, new Cached { List = list, At = System.Diagnostics.Stopwatch.StartNew() });
        return list;
    }
    sealed class Cached { public IList<LightSource> List; public System.Diagnostics.Stopwatch At; }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<aud, Cached> cache = new System.Runtime.CompilerServices.ConditionalWeakTable<aud, Cached>();

    static readonly FieldInfo Stamps = typeof(ak1).GetField("d", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    sealed class Acc { public double X, Y, W; public float Best = -1; public Color Colour; public bool Darkens; public int Tiles; public List<Point> At = new List<Point>(); }
    static IList<LightSource> Collect(Area area)
    {
        var by = new Dictionary<Guid, Acc>();
        int w = area.Width, h = area.Height;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var t = Areas.Tile(area.Game, x, y);
                var stamps = t == null ? null : Stamps.GetValue(t) as Dictionary<Guid, c3y>;
                if (stamps == null || stamps.Count == 0) continue;
                foreach (var s in stamps.Values)
                {
                    var f = s == null ? null : s.a();
                    if (f == null) continue;
                    var light = f.aej();
                    var color = light.b();
                    float bright = (color.R + color.G + color.B) / 765f;
                    Acc a;
                    if (!by.TryGetValue(s.c(), out a)) by[s.c()] = a = new Acc { Darkens = light.a() == Ouroboros.Playfield.Lightning.LightType.Decrement };
                    double weight = Math.Max(0.01, bright);
                    a.X += (x + 0.5) * weight; a.Y += (y + 0.5) * weight; a.W += weight; a.Tiles++; a.At.Add(new Point(x, y));
                    if (bright > a.Best) { a.Best = bright; a.Colour = color; }
                }
            }
        var list = new List<LightSource>(by.Count);
        foreach (var kv in by)
        {
            var a = kv.Value;
            var center = new Vector2((float)(a.X / a.W), (float)(a.Y / a.W));
            float r = 0;
            foreach (var p in a.At) r = Math.Max(r, Vector2.Distance(center, new Vector2(p.X + 0.5f, p.Y + 0.5f)));
            list.Add(new LightSource { Id = kv.Key, Center = center, Radius = r, Color = a.Colour, Darkens = a.Darkens, Tiles = a.Tiles });
        }
        return list.AsReadOnly();
    }

    // The GameLighting requests, kept as a hook's handlers: each belongs to its mod (gone when it is reloaded or
    // switched off) and one that keeps failing is switched off by the hooks' rule (10 in a row).
    static readonly Hook<Func<float>> requests = new Hook<Func<float>>("Lights.GameLighting");
    static float strength = 1f;
    // Works' handler on Modify only while there are GameLighting requests (without any, Modify.Any stays
    // false and the hook costs nothing).
    static readonly Action<ObjectLight> gameLightingHandler = GameLightingOn;
    static bool listening;
    static void Listen()
    {
        bool want = requests.Any;
        if (want == listening) return;
        listening = want;
        if (want) Modify.Add("UnderRailWorks", gameLightingHandler, HookOrder.First);
        else { Modify.Remove(gameLightingHandler); strength = 1f; }
    }
    static void GameLightingOn(ObjectLight light)
    {
        if (!light.InSight || strength >= 1f) return;
        light.Color = Color.Lerp(Color.White, light.Color, strength);
    }
    // Once per world pass: the requests multiplied (and Works' Modify handler added or taken off to match: a request
    // also goes with its mod or when switched off).
    internal static void Frame()
    {
        Listen();
        var list = requests.Snapshot;
        float v = 1f;
        for (int i = 0; i < list.Length; i++)
        {
            long t = requests.Starting();
            try { v *= MathHelper.Clamp(list[i](), 0f, 1f); requests.Succeeded(list, i); }
            catch (Exception ex) { requests.Failed(list, i, ex); }
            finally { requests.Done(i, t); }
        }
        strength = v;
    }

    // a7m.a(b0b, bool inSight): the light a thing's layers are multiplied by, through Modify's handlers (no
    // closure, one reused argument: every thing, every frame).
    static readonly ObjectLight lightArgs = new ObjectLight();
    internal static void Light(b0b thing, bool inSight, ref Color light)
    {
        var hook = Modify;
        if (!hook.Any) return;
        var a = lightArgs;
        a.Object = new MapObject(thing); a.InSight = inSight; a.Color = light;
        var list = hook.Snapshot;
        for (int i = 0; i < list.Length; i++) { long t = hook.Starting(); try { list[i](a); hook.Succeeded(list, i); } catch (Exception ex) { hook.Failed(list, i, ex); } finally { hook.Done(i, t); } }
        light = a.Color;
        a.Object = default(MapObject);
    }
}

// One thing's light for Lights.Modify: the thing, whether it's in sight, and the light it's drawn with (settable).
// One object is reused for every thing: read and set it in the handler, don't keep it.
public sealed class ObjectLight
{
    internal ObjectLight() { }
    // The thing being lit: a character (Object.Character), a wall piece, a prop, a floor tile.
    public MapObject Object { get; internal set; }
    // In the player's sight: lit by the game's lighting. False: usually the fog of war's remembered color (Color is
    // then that, not the light).
    public bool InSight { get; internal set; }
    // The light its layers are multiplied by (the game's, after earlier handlers); set it to change this thing's light.
    public Color Color { get; set; }
}

static class LightsHooks
{
    internal static void Install(HarmonyLib.Harmony harmony)
    {
        var m = typeof(a7m).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(b0b), typeof(bool) }, null);
        if (m == null || m.ReturnType != typeof(Color)) throw new MissingMethodException("a7m.a(b0b, bool) -> Color (a thing's light)");
        harmony.Patch(m, postfix: new HarmonyLib.HarmonyMethod(typeof(LightsHooks).GetMethod("Lit", BindingFlags.Static | BindingFlags.NonPublic)));
    }
    static void Lit(b0b __0, bool __1, ref Color __result)
    {
        try { Lights.Light(__0, __1, ref __result); } catch (Exception ex) { PatchGuard.Failed("Lights.Light", ex); }
    }
}
}
