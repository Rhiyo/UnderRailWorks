// UnderRailWorks: the world-drawing points the game calls (Harmony patches made at the start: EngineFixHooks.cs).
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using UnderRailWorks;

namespace UnderRailWorks.Internal
{

// The points the game calls (EngineFixHooks' "world drawing" group, all or none): they run WorldDraw's
// events and Outlines, then the game's own step unless a handler did it. Works' own steps in them fail through Guard
// (the frame carries on); the game's own drawing (Look's layer.f3) isn't caught here.
public static class WorldDrawHooks
{
    public static bool Reverse(bool down) { return Outlines.Reverse(down); }
    public static bool Interactive(bool takesInput) { return Outlines.Interactive(takesInput); }
    public static void Add(bym layers, a2f outline) { Outlines.Added(layers, outline); layers.a(outline); }

    // LayerColor's change to the layer drawn now, put back once it's drawn (scenery layers are kept between frames).
    static a2f tinted; static Color? tintWas;
    static void Untint() { if (tinted != null) { var l = tinted; tinted = null; Layers.SetTint(l, tintWas); } }

    public static void Drawn(a7m view, cp9 context, a2f layer, bool shaderPass)
    {
        try
        {
            Untint();
            string colouredBy = null;
            if (!shaderPass) { World.LayerDrawn(layer); if (WorldDraw.LayerColor.Any && layer.d != null) colouredBy = Colour(layer); }
            if (DrawTrace.On) DrawTrace.Layer(layer, shaderPass, colouredBy);
            var hook = WorldDraw.LayerStarting;
            if (!hook.Any) return;
            var e = starting; e.View = new WorldView(view); e.Context = new DrawContext(context); e.Layer = new Layer(layer); e.ShaderPass = shaderPass;
            var list = hook.Snapshot;     // every world layer: no closure per call
            for (int i = 0; i < list.Length; i++) { long t = hook.Starting(); try { list[i](e); } catch (Exception ex) { hook.Failed(list, i, ex); } finally { hook.Done(i, t); } }
        }
        catch (Exception ex) { Guard.Failed("world drawing (layer start)", ex); }
    }
    // One argument object each for the per-layer events (thousands a frame), reused.
    static readonly LayerStart starting = new LayerStart();
    static readonly LayerDraw drawing = new LayerDraw();
    static readonly LayerTint tint = new LayerTint();

    // Who changed the colour (for works.drawtrace), or null.
    static string Colour(a2f layer)
    {
        var hook = WorldDraw.LayerColor;
        var was = Layers.Tint(layer);
        var start = was ?? Color.White;
        var e = tint; e.Layer = new Layer(layer); e.Color = start;
        var list = hook.Snapshot;
        string by = null;
        for (int i = 0; i < list.Length; i++)
        {
            long t = hook.Starting();
            var before = e.Color;
            try { list[i](e); } catch (Exception ex) { e.Color = before; hook.Failed(list, i, ex); } finally { hook.Done(i, t); }
            if (DrawTrace.On && e.Color != before) by = (by == null ? "" : by + ", ") + hook.OwnerAt(list, i);
        }
        var color = e.Color; e.Layer = default(Layer);
        if (color == start) return null;
        tinted = layer; tintWas = was;
        Layers.SetTint(layer, color);
        WorldDraw.Coloured++;
        return by ?? "?";
    }

    // a7m.a's a2f.f3 call: every mod's route requests (RouteLayer), then the layer into each picture they ask for.
    static readonly LayerRoute route = new LayerRoute();
    static a2f lookLayer; static cp9 lookContext; static bkx lookView; static a7m extrasView; static ak1 extrasTile;
    static readonly Action LookNow = () => Look(lookLayer, lookContext, lookView);
    static readonly Action ExtrasNow = () => WorldDraw.TileExtrasNow(extrasView, lookContext, extrasTile);
    static readonly Action<string> TraceLine = DrawTrace.Line;
    public static void DrawLayer(a2f layer, cp9 context, bkx view)
    {
        try
        {
            var hook = WorldDraw.RouteLayer;
            if (!hook.Any) { Look(layer, context, view); return; }
            route.Reset(); route.Layer = new Layer(layer); route.Tile = default(MapTile);
            var list = hook.Snapshot;
            for (int i = 0; i < list.Length; i++)
            {
                long t = hook.Starting();
                route.mod = hook.OwnerAt(list, i);
                try { list[i](route); }
                catch (Exception ex) { hook.Failed(list, i, ex); }
                finally { hook.Done(i, t); }
            }
            lookLayer = layer; lookContext = context; lookView = view;
            Passes.Carry(route, LookNow, DrawTrace.On ? TraceLine : null);
        }
        finally { lookLayer = null; lookView = null; Untint(); }
    }
    // How a layer looks: a mod's DrawLayer, else the game's a2f.f3. A look that changed the render target is stopped.
    static readonly Microsoft.Xna.Framework.Graphics.RenderTargetBinding[] targetsBefore = new Microsoft.Xna.Framework.Graphics.RenderTargetBinding[4], targetsAfter = new Microsoft.Xna.Framework.Graphics.RenderTargetBinding[4];
    internal static void Look(a2f layer, cp9 context, bkx view)
    {
        var hook = WorldDraw.DrawLayer;
        if (hook.Any)
        {
            var e = drawing; e.Layer = new Layer(layer); e.Context = new DrawContext(context); e.View = new LayerView(view);
            var device = DrawContexts.Device(context);
            var list = hook.Snapshot;
            for (int i = list.Length - 1; i >= 0; i--)
            {
                long t = hook.Starting();
                int before = device.GetRenderTargetsNoAllocEXT(targetsBefore);
                try
                {
                    if (!list[i](e)) continue;
                    int after = device.GetRenderTargetsNoAllocEXT(targetsAfter);
                    bool same = after == before;
                    for (int k = 0; same && k < before && k < targetsBefore.Length; k++) same = targetsBefore[k].RenderTarget == targetsAfter[k].RenderTarget;
                    if (!same)
                    {
                        if (before == 0) device.SetRenderTarget(null); else device.SetRenderTargets(Copy(targetsBefore, before));
                        throw new InvalidOperationException("its DrawLayer handler changed the render target (draw with context.Batch into whatever is set; see WorldDraw.DrawLayer)");
                    }
                    WorldDraw.Looked++; if (Passes.InModPicture) WorldDraw.LookedInPicture++;
                    Passes.Count(WorldDraw.LookedBy, hook.OwnerAt(list, i));
                    if (DrawTrace.On) DrawTrace.Line("      drawn by " + hook.OwnerAt(list, i) + "'s look" + (Passes.InModPicture ? " (into a mod's picture)" : ""));
                    return;
                }
                catch (Exception ex) { hook.Failed(list, i, ex); }
                finally { hook.Done(i, t); }
            }
        }
        layer.f3(context, view);
    }
    static Microsoft.Xna.Framework.Graphics.RenderTargetBinding[] Copy(Microsoft.Xna.Framework.Graphics.RenderTargetBinding[] a, int n)
    {
        var r = new Microsoft.Xna.Framework.Graphics.RenderTargetBinding[n]; Array.Copy(a, r, n); return r;
    }

    public static void TileExtras(a7m view, cp9 context, ak1 tile)
    {
        if (DrawTrace.On) DrawTrace.Line("    tile " + tile.Location.X + "," + tile.Location.Y + " extras");
        var hook = WorldDraw.RouteTileExtras;
        if (!hook.Any) { WorldDraw.TileExtrasNow(view, context, tile); return; }
        try
        {
            route.Reset(); route.Layer = default(Layer); route.Tile = new MapTile(tile);
            var list = hook.Snapshot;
            for (int i = 0; i < list.Length; i++)
            {
                long t = hook.Starting();
                route.mod = hook.OwnerAt(list, i);
                try { list[i](route); }
                catch (Exception ex) { hook.Failed(list, i, ex); }
                finally { hook.Done(i, t); }
            }
            extrasView = view; extrasTile = tile; lookContext = context;
            Passes.Carry(route, ExtrasNow, DrawTrace.On ? TraceLine : null);
        }
        finally { extrasView = null; extrasTile = null; lookContext = null; }
    }

    // The world pass's start (after its first cp9.a(), no batch begun).
    // The world pass's draw context (cp9: the game has one), for ShaderPassStarting, which the game's code calls without it.
    static cp9 passContext;
    public static void WorldStarting(a7m view, cp9 context)
    {
        try
        {
            passContext = context;
            Untint();
            Lights.Frame();
            DrawTrace.FrameStarting();
            PostProcess.Starting(view, context);
            Passes.Starting(view, context);
            if (DrawTrace.On) DrawTrace.Line("world pass starts" + (WorldDraw.PostProcess.Any ? " (into Works' picture for post-processing)" : ""));
        }
        catch (Exception ex) { Guard.Failed("world drawing (start)", ex); }
    }

    public static void WorldDone(a7m view, cp9 context)
    {
        try
        {
            Untint();
            World.WorldDone();
            if (DrawTrace.On) DrawTrace.Line("world done: " + Owners(WorldDraw.WorldDone) + "; game lighting at " + Lights.GameStrength.ToString("0.##"));
            if (WorldDraw.WorldDone.Any) { var e = new WorldStep { View = new WorldView(view), Context = new DrawContext(context) }; WorldDraw.WorldDone.Run(h => h(e)); }
            Passes.Done();
            if (DrawTrace.On && WorldDraw.PostProcess.Any) DrawTrace.Line("post-processing: " + Owners(WorldDraw.PostProcess) + ", in this order");
            PostProcess.Done(view, context);
        }
        catch (Exception ex) { Guard.Failed("world drawing (done)", ex); }
    }

    public static void BeforePass(a7m view)
    {
        try
        {
            Outlines.BeforePass(view);
            if (DrawTrace.On) DrawTrace.Line("outline pass starts (ShaderPassStarting: " + Owners(WorldDraw.ShaderPassStarting) + ")");
            if (WorldDraw.ShaderPassStarting.Any) { var e = new WorldStep { View = new WorldView(view), Context = new DrawContext(passContext) }; WorldDraw.ShaderPassStarting.Run(h => h(e)); }
        }
        catch (Exception ex) { Guard.Failed("world drawing (outline pass start)", ex); }
    }

    public static void AfterPass(a7m view, cp9 context)
    {
        try
        {
            if (WorldDraw.ShaderPassDone.Any) { var e = new WorldStep { View = new WorldView(view), Context = new DrawContext(context) }; WorldDraw.ShaderPassDone.Run(h => h(e)); }
            Outlines.AfterPass(view);
            DrawTrace.FrameDone();
        }
        catch (Exception ex) { Guard.Failed("world drawing (outline pass done)", ex); }
    }
    static string Owners<T>(HookBase<T> hook) where T : class
    {
        var list = hook.Snapshot;
        if (list.Length == 0) return "no handlers";
        var names = new List<string>();
        for (int i = 0; i < list.Length; i++) names.Add(hook.OwnerAt(list, i) ?? "?");
        return string.Join(", ", names.ToArray());
    }
}
}
