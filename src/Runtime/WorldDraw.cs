// UnderRailWorks: world-drawing events and outlines (the drawing area of the API).
// The game calls the methods at the bottom (through WorldDrawHooks, Harmony patches made at the start) at fixed points of the game's world pass (a7m) and creature outline
// builder (eg0). Mods add handlers to the events (Hooks.cs: Hook = every handler runs, ReplaceHook = the
// handler that takes the step replaces the game's; asked from the lowest mod in the load order up). With no handlers each point does exactly what the stock game does.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// Arguments of WorldDraw.LayerStarting: a world layer about to go through the world pass. One object, reused for every
// layer: read it in the handler, don't keep it.
public sealed class LayerStart
{
    internal LayerStart() { }
    // The world view being drawn.
    public WorldView View { get; internal set; }
    // The draw context (the world batch, begun).
    public DrawContext Context { get; internal set; }
    // The layer.
    public Layer Layer { get; internal set; }
    // True for step 4's outline layers (the shader pass), false for the world pass's own.
    public bool ShaderPass { get; internal set; }
}
// Arguments of WorldDraw.DrawLayer: a layer to draw with its look. One object, reused for every layer: read it in the
// handler, don't keep it.
public sealed class LayerDraw
{
    internal LayerDraw() { }
    // The layer.
    public Layer Layer { get; internal set; }
    // The draw context: draw with Context.Batch (the world batch, begun) into whatever is set.
    public DrawContext Context { get; internal set; }
    // The game's view of the layer (for Layer.DrawAsGame and WorldDraw.LayerStep).
    public LayerView View { get; internal set; }
}
// Arguments of WorldDraw.WorldDone, ShaderPassStarting and ShaderPassDone: the world view and the draw context at that
// step.
public sealed class WorldStep
{
    internal WorldStep() { }
    // The world view being drawn.
    public WorldView View { get; internal set; }
    // The draw context (DrawContext.IsNull at ShaderPassStarting before the first world pass).
    public DrawContext Context { get; internal set; }
}

// Arguments of WorldDraw.LayerColor: a world layer and its colour this frame, which handlers change. One object is
// reused for every layer: don't keep it.
public sealed class LayerTint
{
    internal LayerTint() { }
    // The layer about to be drawn.
    public Layer Layer { get; internal set; }
    // Its colour this frame: set it to tint or fade the layer. It starts as the game's tint (usually white), then holds
    // what the handlers before this one left. Colours are premultiplied: Color * 0.5f fades to half, R/G/B scaled
    // alone tints.
    public Color Color { get; set; }
}

// Arguments of WorldDraw.InterfaceOffset: where the off-screen picture the interface is drawn into is placed. One
// object is reused: don't keep it.
public sealed class InterfacePlace
{
    internal InterfacePlace() { }
    // The picture's top-left corner in screen pixels; set it when the interface is drawn into a picture of yours.
    // null (as it starts): the interface isn't, nothing is mapped. The last handler to set it wins.
    public Vector2? From { get; set; }
}

// World-drawing events: each layer's colour, drawing and route, the finished world, and pictures of mods' own.
public static class WorldDraw
{

    // One frame of the world, in order (docs/Drawing.md has the picture; `works.drawtrace` logs a real one):
    //   1. the world pass starts (into Works' picture while a mod has a PostProcess effect)
    //   2. tiles from the back of the view to the front; on each, its things' layers (floors, walls, props, creatures:
    //      a floor tile next to a character is often drawn after it), each through LayerColor -> LayerStarting ->
    //      RouteLayer (hide, copy, split) -> DrawLayer (its look); after each tile's floor, its extras (the grid,
    //      transition tiles, then TileExtrasDrawn: TileMarks and mods' own) through RouteTileExtras
    //   3. WorldDone (Wall Vision cuts its keyholes here), splits onto the pictures below them, then PostProcess effects
    //   4. the shader pass: Tab outlines (ShaderPassStarting / ShaderPassDone), over the processed world
    //   5. the interface (Ui, Hud, Ui.Overlay)
    // Two levels (docs/Drawing.md; all of it experimental, docs/Versioning.md):
    // - Composing: LayerColor, TileMarks, PostProcess, Lights, World.ToScreen/TileBounds, Character.ScreenBounds, Ui.Overlay. Every
    //   mod's changes show together, and none of them can break another mod's drawing.
    // - The world pass itself: layer by layer, render targets and batches. Built for Wall Vision; a mod that
    //   uses it shares the frame with Wall Vision's keyhole, so keep to the rules on each member.
    //
    // A drawing handler that throws may have left a batch open or another render target set: that mod's drawing
    // handlers (all of them, its outline requests and tile marks) are removed for the rest of the session at its first
    // error, so the game's own drawing goes on as stock. The game itself keeps running; the Mods tab shows the error.
    static WorldDraw()
    {
        foreach (var h in All) h.SetOnFailure(StopDrawing);
    }
    static HookOwner[] All { get { return new HookOwner[] { LayerColor, PostProcess, LayerStarting, RouteLayer, DrawLayer, RouteTileExtras, TileExtrasDrawn, WorldDone, ShaderPassStarting, ShaderPassDone, InterfaceOffset }; } }
    static readonly HashSet<string> stopped = new HashSet<string>();
    internal static void StopDrawing(string mod)
    {
        if (mod == null) return;
        lock (stopped) if (!stopped.Add(mod)) return;
        foreach (var h in All) ((IModOwned)h).RemoveOwner(mod);
        Outlines.Forget(mod);
        TileMarks.Forget(mod);
        Passes.Forget(mod);
        Log.Error("mods: " + mod + ": an error while drawing; its drawing is off until the game restarts");
        lock (stopped) stopped.Remove(mod);     // a reloaded copy may add handlers again
    }

    // Step 2, first for each world layer that has a sprite (not the shader pass's outlines): its colour (LayerTint.Color,
    // settable; LayerTint.Layer). Every handler runs, in load order, each on what the one before left, so tints from
    // several mods combine. The change holds for this drawing only; the layer's tint is put back after. A handler that
    // throws leaves the colour as it was before it.
    public static readonly Hook<Action<LayerTint>> LayerColor = new Hook<Action<LayerTint>>("WorldDraw.LayerColor");

    // Step 3, after WorldDone: the finished world (Wall Vision's keyhole included) as a picture; draw the next one into
    // picture.Output and return true (false: you drew nothing, the picture goes on unchanged). Effects run in load order
    // (HookOrder to go earlier or later) and each gets the one before's result. Tab outlines and the interface come
    // after and aren't processed. While any effect is added the world pass draws into Works' picture; it costs a
    // screen-sized copy per effect per frame.
    public static readonly Hook<Func<WorldPicture, bool>> PostProcess = new Hook<Func<WorldPicture, bool>>("WorldDraw.PostProcess");

    // Step 2, after LayerColor (as the world pass starts drawing a layer): each layer the world pass draws, in
    // drawing order (back to front); also step 4's outline layers (shaderPass true). The world batch is begun.
    // Watch only: don't draw or change render targets here. LayerStart: View, Context, Layer, ShaderPass.
    public static readonly Hook<Action<LayerStart>> LayerStarting = new Hook<Action<LayerStart>>("WorldDraw.LayerStarting");
    // Step 2, after LayerStarting: where a layer goes, asked by every mod (docs/Drawing.md, "Where layers go"). Add
    // requests to route: Hide (not into the current picture), AlsoInto (copied into a picture: your own from Picture, the
    // current one, or one below a split, with an optional blend), SplitHere (from this layer on the world goes into a
    // picture of your mod's, put onto the one before after WorldDone). Every mod's requests combine; Works switches the
    // render targets and batches and draws each copy with every mod's look (DrawLayer) and tint. Don't draw or change
    // render targets here. The layer is route.Layer.
    public static readonly Hook<Action<LayerRoute>> RouteLayer = new Hook<Action<LayerRoute>>("WorldDraw.RouteLayer");
    // Step 2, when the layer is drawn (into each picture its route sends it to, or by a mod through LayerStep): how it looks. Return true to
    // draw it yourself instead of the game. Draw with context.Batch (the world batch,
    // begun) into whatever is set: the layer may be going into a split's or a mod's picture. Don't end or begin batches
    // or change render targets here; a handler that does is stopped like one that throws. One mod draws a layer (asked
    // from the lowest mod in the load order up); for tints and fades use LayerColor, which composes. LayerDraw: Layer,
    // Context, View.
    public static readonly ReplaceHook<Func<LayerDraw, bool>> DrawLayer = new ReplaceHook<Func<LayerDraw, bool>>("WorldDraw.DrawLayer");
    // Step 2, after each tile's floor: where its extras go (the tile grid, transition tiles, Works' tile
    // marks), as RouteLayer (route.Tile is the tile, route.Layer.IsNull).
    public static readonly Hook<Action<LayerRoute>> RouteTileExtras = new Hook<Action<LayerRoute>>("WorldDraw.RouteTileExtras");
    // A screen-sized picture of your mod's for RouteLayer's AlsoInto (e.g. characters copied for a glow), kept between
    // frames and cleared at its first drawing in each frame (DrawnThisFrame). Read it from WorldDone or PostProcess.
    public static PassPicture Picture(WorksMod mod, string name) { if (mod == null) throw new ArgumentNullException("mod"); return Passes.Picture(mod.Id, name); }
    // Debugging: true while works.drawtrace is recording frames (from WorldStarting to the end of the outline pass of
    // each traced frame). Check it before building a Trace line that costs something.
    public static bool Tracing { get { return DrawTrace.On; } }
    // Debugging: adds a line to drawtrace.txt (works.drawtrace) at this point of the frame, among the layers in
    // drawing order, as "  <mod id>: <line>": your mod's decisions (what it cut, copied or skipped, and why) beside the
    // layers they were about. Does nothing while no trace is recording (Tracing).
    public static void Trace(WorksMod mod, string line)
    {
        if (!DrawTrace.On) return;
        if (mod == null) throw new ArgumentNullException("mod");
        DrawTrace.Line("  " + mod.Id + ": " + line);
    }
    // Debugging: saves a picture's pixels (a render target of yours, a PassPicture's Target...) as they are, alpha
    // and premultiplied colour unchanged, so sampled values are what was drawn, into Works' folder as
    // drawdumps\<mod id>-<name>.png; part: only that rectangle (null: all of it). Returns the file's path, or null when
    // it couldn't be read or written (logged). Not while the picture is the render target (set the screen or another
    // target first); it reads the picture back from the GPU, so call it once, not every frame.
    public static string SavePicture(WorksMod mod, Microsoft.Xna.Framework.Graphics.Texture2D picture, string name, Rectangle? part = null)
    {
        if (mod == null) throw new ArgumentNullException("mod");
        if (picture == null) throw new ArgumentNullException("picture");
        return DrawDumps.Save(mod.Id, picture, name, part);
    }
    // Step 3: the world pass is done (world batch ended; the current picture, a split's if any, still set), before
    // splits are put onto the pictures below them, before PostProcess and before the screen is set again. WorldStep:
    // View, Context.
    public static readonly Hook<Action<WorldStep>> WorldDone = new Hook<Action<WorldStep>>("WorldDraw.WorldDone");
    // Step 4: start / end of the pass for layers with their own shader (outlines), on the screen. Outline layers are in
    // View.ShaderLayers["Outline"]; outlines built only for mods are already taken out (Outlines.IsHidden). WorldStep:
    // View, Context (the world pass's).
    public static readonly Hook<Action<WorldStep>> ShaderPassStarting = new Hook<Action<WorldStep>>("WorldDraw.ShaderPassStarting");
    // Step 4, its end: the shader pass has drawn its layers; Outlines.All still answers for this frame here. WorldStep:
    // View, Context.
    public static readonly Hook<Action<WorldStep>> ShaderPassDone = new Hook<Action<WorldStep>>("WorldDraw.ShaderPassDone");
    // The interface is being drawn into an off-screen picture: a handler whose picture it is sets InterfacePlace.From
    // (its top-left in screen pixels; every handler runs in load order, so the lowest mod in the load order that sets
    // it wins), and UiScaleFix maps drawing by it. Left null: no picture, nothing mapped.
    public static readonly Hook<Action<InterfacePlace>> InterfaceOffset = new Hook<Action<InterfacePlace>>("WorldDraw.InterfaceOffset");

    // Step 2, in each tile's extras step, right after the game's own extras (the grid, transition tiles), into the same
    // picture: draw on the tile's floor with extras.Context.Batch (the world batch, begun), e.g. TileMarks.Draw. Runs
    // wherever the extras go: the screen, a split's picture (Wall Vision's keyhole carries them), a mod's copy
    // (RouteTileExtras), and TileExtrasStep. Works' TileMarks are drawn by Works' own handler here (HookOrder.First).
    // Don't begin or end batches or change render targets; a handler that throws stops its mod's drawing as the other
    // drawing hooks do. The argument is reused for every tile: don't keep it.
    public static readonly Hook<Action<TileExtras>> TileExtrasDrawn = new Hook<Action<TileExtras>>("WorldDraw.TileExtrasDrawn");

    // The game's own tile-extras step.
    internal static readonly Action<a7m, cp9, ak1> GameTileExtras = (Action<a7m, cp9, ak1>)Delegate.CreateDelegate(typeof(Action<a7m, cp9, ak1>),
        typeof(a7m).GetMethod("b", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(cp9), typeof(ak1) }, null));
    // A tile's extras drawn into whatever is set: the game's, then every TileExtrasDrawn handler (TileMarks among them).
    public static void TileExtrasStep(WorldView view, DrawContext context, MapTile tile) { TileExtrasNow(view.Game, context.Game, tile.Game); }
    // The step itself: the game's extras, then the TileExtrasDrawn handlers (no closure per tile: a hot path).
    static readonly TileExtras extrasArgs = new TileExtras();
    internal static void TileExtrasNow(a7m view, cp9 context, ak1 tile)
    {
        GameTileExtras(view, context, tile);
        var hook = TileExtrasDrawn;
        if (!hook.Any || tile == null) return;
        var a = extrasArgs;
        a.View = new WorldView(view); a.Context = new DrawContext(context); a.Tile = new MapTile(tile);
        var list = hook.Snapshot;
        for (int i = 0; i < list.Length; i++) { long t = hook.Starting(); try { list[i](a); } catch (Exception ex) { hook.Failed(list, i, ex); } finally { hook.Done(i, t); } }
        a.View = default(WorldView); a.Context = default(DrawContext); a.Tile = default(MapTile);
    }
    // A layer drawn into whatever is set, with its look: the mod's whose DrawLayer takes it, else the game's way.
    public static void LayerStep(Layer layer, DrawContext context, LayerView view) { WorldDrawHooks.Look(layer.Game, context.Game, view.Game); }

    static readonly InterfacePlace place = new InterfacePlace();
    internal static bool Offset(out Vector2 from)
    {
        from = Vector2.Zero;
        var hook = InterfaceOffset;
        if (!hook.Any) return false;
        place.From = null;
        var list = hook.Snapshot;     // every interface draw: no closure per call
        for (int i = 0; i < list.Length; i++)
        {
            long t = hook.Starting(); var before = place.From;
            try { list[i](place); hook.Succeeded(list, i); } catch (Exception ex) { place.From = before; hook.Failed(list, i, ex); } finally { hook.Done(i, t); }
        }
        var found = place.From; place.From = null;
        if (found == null) return false;
        from = found.Value;
        return true;
    }

    // works.drawstats: what the composing parts and the routes did since the last call.
    internal static long Coloured, Looked, LookedInPicture, MarksDrawn, MarksInPicture;
    internal static readonly Dictionary<string, long> LookedBy = new Dictionary<string, long>();
    internal static string Stats()
    {
        Func<Dictionary<string, long>, string> who = d => d.Count == 0 ? "" : " (" + string.Join(", ", System.Linq.Enumerable.Select(d, kv => kv.Key + " " + kv.Value)) + ")";
        var s = "drawstats: layers coloured " + Coloured + ", hidden " + Passes.Hidden + who(Passes.HiddenBy) + ", copied " + Passes.Copies + who(Passes.CopiedBy)
            + ", splits " + Passes.Splits + who(Passes.SplitBy) + ", drawn by a mod's look " + Looked + who(LookedBy)
            + " (into a mod's picture " + LookedInPicture + "), tile marks drawn " + MarksDrawn + " (into a mod's picture " + MarksInPicture + ")"
            + ", post-processed frames " + UnderRailWorks.PostProcess.Frames + " (effects drawn " + UnderRailWorks.PostProcess.Effects + ")";
        UnderRailWorks.PostProcess.Frames = UnderRailWorks.PostProcess.Effects = 0;
        Coloured = Looked = LookedInPicture = MarksDrawn = MarksInPicture = 0; LookedBy.Clear();
        Passes.Hidden = Passes.Copies = Passes.Splits = 0; Passes.HiddenBy.Clear(); Passes.CopiedBy.Clear(); Passes.SplitBy.Clear();
        return s;
    }
}

// One tile's extras step, for WorldDraw.TileExtrasDrawn: the view, the draw context (its batch begun) and the tile.
// One object is reused for every tile: read it in the handler, don't keep it.
public sealed class TileExtras
{
    internal TileExtras() { }
    // The world view being drawn.
    public WorldView View { get; internal set; }
    // The draw context: draw with Context.Batch (begun), into whatever is set.
    public DrawContext Context { get; internal set; }
    // The tile whose extras these are (Tile.Location: its tile coordinates).
    public MapTile Tile { get; internal set; }
}

// Creature outlines (the game builds them while Tab or the reverse-highlight key is held, or a creature is hovered, or in
// combat with Always). A mod can ask for outlines for every creature Tab would outline, all the time and during zone
// transitions too (Request); those extra outlines are hidden: Works takes them out of the game's shader pass, and
// mods draw them as they like (e.g. only where the creature is covered). The game's own outlines stay as they are.
public static class Outlines
{
    // Each mod's "I want outlines" / "pick through" questions, kept as a hook's handlers: a mod's go when it is
    // reloaded or switched off, and one that throws counts as no, is reported to its mod, and after 10 failures in a
    // row is switched off (the hooks' rule).
    internal sealed class Asks
    {
        readonly Hook<Func<bool>> hook;
        internal Asks(string what) { hook = new Hook<Func<bool>>(what); }
        internal void Add(WorksMod mod, Func<bool> wanted)
        {
            if (mod == null || wanted == null) throw new ArgumentNullException(mod == null ? "mod" : "wanted");
            hook.Add(mod, wanted);
        }
        internal void RemoveOwner(string mod) { ((IModOwned)hook).RemoveOwner(mod); }
        internal void Remove(WorksMod mod, Func<bool> wanted)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            hook.Remove(wanted);
        }
        static readonly Func<Func<bool>, bool> Ask = wanted => wanted();
        // True if any mod's question says yes (asked from the last in load order; the rest not asked then).
        internal bool Any() { return hook.Any && hook.RunUntil(Ask); }
    }
    static readonly Asks Requests = new Asks("Outlines.Request"), PickRequests = new Asks("Outlines.PickThrough");
    static bool Requested() { return Requests.Any(); }
    internal static void Forget(string mod) { Requests.RemoveOwner(mod); PickRequests.RemoveOwner(mod); }

    // The game's Character Outlines option is "Never" (no outlines at all, as with Tab); false without a game running.
    public static bool GameOff
    {
        get { var game = bpo.GetService<cnk>(); return game != null && game.aq1().b().k() == TimelapseVertigo.Common.Settings.OutlinesOption.Never; }
    }

    // Asks for outlines on every creature Tab would outline, all the time and during zone transitions, while wanted
    // returns true (checked each frame, e.g. "my effect is on"); the extra ones are hidden (IsHidden). A wanted that
    // throws counts as false and is reported; one that fails 10 times in a row is switched off (the hooks' rule). Taken back with Outlines.RemoveRequest; gone
    // when the mod is reloaded or switched off.
    public static void Request(WorksMod mod, Func<bool> wanted) { Requests.Add(mod, wanted); }
    // Takes back a question given to Outlines.Request (the same delegate). Nothing happens if it isn't there.
    public static void RemoveRequest(WorksMod mod, Func<bool> wanted) { Requests.Remove(mod, wanted); }

    // Hidden outlines still pick their creature, as Tab's outlines do: the game checks outline layers before the
    // world's and keeps their creature even when a wall comes next (the world view's hit test), so a character behind
    // scenery can be hovered and clicked without Tab. Ask with Request too (no outline, nothing to pick). wanted:
    // checked each frame (one that throws: false, reported, switched off after 10 failures in a row). Taken back with
    // Outlines.RemovePickThrough; gone when the mod is reloaded or switched off.
    public static void PickThrough(WorksMod mod, Func<bool> wanted) { PickRequests.Add(mod, wanted); }
    // Takes back a question given to Outlines.PickThrough (the same delegate). Nothing happens if it isn't there.
    public static void RemovePickThrough(WorksMod mod, Func<bool> wanted) { PickRequests.Remove(mod, wanted); }
    static bool PickWanted() { return PickRequests.Any(); }
    // a7m.y: the layers the hit test checks, in drawing order (List<cy5>; cy5(layer, from the shader pass)).
    static readonly System.Reflection.FieldInfo HitList = typeof(a7m).GetField("y", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly);

    static readonly ConditionalWeakTable<a2f, object> HiddenSet = new ConditionalWeakTable<a2f, object>();
    static readonly ConditionalWeakTable<bym, object> HasSet = new ConditionalWeakTable<bym, object>();
    static readonly object Mark = new object();

    // Built only because a mod asked: the game doesn't draw it.
    public static bool IsHidden(Layer outline) { return IsHidden(outline.Game); }
    internal static bool IsHidden(a2f outline) { object m; return outline != null && HiddenSet.TryGetValue(outline, out m); }
    // The layer set (new every frame) got an outline this frame: Tab would outline this creature.
    public static bool Has(LayerSet layers) { return Has(layers.Game); }
    internal static bool Has(bym layers) { object m; return layers != null && HasSet.TryGetValue(layers, out m); }

    // This frame's outlines in the game's pass order, with whether each is hidden (taken out of the pass); valid from
    // ShaderPassStarting to ShaderPassDone (empty otherwise).
    public static IList<KeyValuePair<Layer, bool>> All(WorldView view)
    {
        List<KeyValuePair<a2f, bool>> list;
        var result = new List<KeyValuePair<Layer, bool>>();
        if (Frames.TryGetValue(view.Game, out list)) foreach (var kv in list) result.Add(new KeyValuePair<Layer, bool>(new Layer(kv.Key), kv.Value));
        return result;
    }
    static readonly ConditionalWeakTable<a7m, List<KeyValuePair<a2f, bool>>> Frames = new ConditionalWeakTable<a7m, List<KeyValuePair<a2f, bool>>>();

    [ThreadStatic] static bool forced, transition;

    // eg0: the reverse-highlight key check, reached when the outline isn't otherwise shown and Tab isn't held.
    internal static bool Reverse(bool down)
    {
        if (down || !Requested()) return down;
        forced = true;
        return true;
    }

    // eg0 builds outlines only while the world view takes input (mv.w), which is off during zone transitions.
    internal static bool Interactive(bool takesInput)
    {
        bool on = Requested();
        transition = !takesInput && on;
        return takesInput || on;
    }

    // eg0: right before bym.a(outline): the layer is hidden if only a request made it, or during a transition.
    internal static void Added(bym layers, a2f outline)
    {
        // A character's own colour (Character.SetOutlineColor) on its Tab outline; white (hovered, targeted) stays.
        try
        {
            var e = layers == null ? null : layers.b as c5x;
            var c = e == null ? null : Character.Of(e);
            var color = c == null ? null : c.OwnOutlineColor;
            if (color.HasValue && outline != null && outline.v != null)
            {
                object was;
                if (!outline.v.TryGetValue("OutlineColor", out was) || !(was is Color) || (Color)was != Color.White) outline.v["OutlineColor"] = color.Value;
            }
        }
        catch (Exception ex) { Log.Warn("outlines: a character's own colour: " + ex.Message); }
        if (transition) { transition = false; forced = true; }
        if (forced) { forced = false; HiddenSet.Remove(outline); HiddenSet.Add(outline, Mark); }
        HasSet.Remove(layers); HasSet.Add(layers, Mark);
    }

    internal static void BeforePass(a7m view)
    {
        var list = Frames.GetOrCreateValue(view);
        list.Clear();
        var all = WorldViews.ShaderLayers(view);
        List<a2f> outlines;
        if (all == null || !all.TryGetValue("Outline", out outlines)) return;
        foreach (var o in outlines) list.Add(new KeyValuePair<a2f, bool>(o, IsHidden(o)));
        outlines.RemoveAll(IsHidden);
        if (HitList != null && PickWanted())
        {
            var hits = HitList.GetValue(view) as List<cy5>;
            if (hits != null) foreach (var kv in list) if (kv.Value) hits.Add(new cy5(kv.Key, true));
        }
    }

    internal static void AfterPass(a7m view)
    {
        List<KeyValuePair<a2f, bool>> list;
        if (Frames.TryGetValue(view, out list)) list.Clear();
    }
}
}
