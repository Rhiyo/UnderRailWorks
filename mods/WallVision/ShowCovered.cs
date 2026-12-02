// Show Covered / Occluded characters (GameplayFixes + ShowCovered): characters hidden behind scenery are shown where
// they're hidden, with an effect per kind of character (player, hostile, other): Keyhole (class Keyhole, below), Line
// fill, Dithered fill, Fill or Outline. It follows the game's Tab outlines: the characters holding Tab would outline,
// in the same colours, and nothing with Character Outlines "Never".
//
// How the frame is drawn (WorldView): world layers are drawn back to front through WorldView.a(DrawContext, Layer, bool, LayerView), so whatever
// is drawn after a creature is in front of it; layers with their own shader (the outline, u = "Outline") are kept
// aside and drawn after the world in WorldView.b(DrawContext), which is why outlines show through walls.
// - eg0 creates the outline layer when Tab (or the reverse-highlight key) is held: the reverse-highlight check is
//   patched (Reverse) so it's created anyway, and the layer is marked (Add).
// - Drawn records the world layers in drawing order.
// - BeforePass takes the marked layers out of the game's shader pass; AfterPass draws each covered creature's effect
//   through a mask, all within the creature's own area:
//   1. the scenery drawn after the creature that overlaps it (not floors, not other characters), in white, into the
//      mask target (their real shapes);
//   2. the outline, with the game's shader and colour, into the work target (Outline); or the creature's own sprites
//      there, recoloured to the outline's colour (the fills), times the line or dot pattern;
//   3. the work target multiplied by the mask's coverage, then put on screen with ShowCoveredTransparency.
// The targets are screen-sized, so the game's own batch (bc2, with the interface mapping) draws into them exactly where
// it draws on screen.
// Any error while drawing puts the game's drawing state back (batches, render targets, viewport, scissor) and turns the
// feature off for the session (Broken), rather than risking the game's own drawing.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnderRailWorks;

static class ShowCovered
{
    // --- Settings, read once per change (Drawn runs for every layer drawn) -----------------------------------------

    static int settingsSeen = -1;
    static bool on, anyKeyhole;
    static CoveredEffect player, hostile, other;
    static float opacity;
    static void Refresh()
    {
        if (settingsSeen == CoveredSettings.Changes) return;
        settingsSeen = CoveredSettings.Changes;
        on = CoveredSettings.On;
        player = CoveredSettings.Player; hostile = CoveredSettings.Hostile; other = CoveredSettings.Other;
        anyKeyhole = player == CoveredEffect.Keyhole || hostile == CoveredEffect.Keyhole || other == CoveredEffect.Keyhole;
        opacity = 1f - CoveredSettings.FillTransparency / 100f;
    }

    internal static bool Broken;     // an error while drawing: off for the rest of the session
    internal static bool On { get { Refresh(); return on && !Broken; } }

    internal static void Failed(string where, Exception ex)
    {
        if (!Broken) WallVisionMod.Note("occluded characters: " + where + " failed, turned off until the game restarts: " + ex);
        Broken = true;
    }

    // The screen-sized targets match what is being drawn: not while the game draws a save's screenshot (its picture
    // isn't screen-sized; the keyhole still shows).
    internal static bool Fits(GraphicsDevice g) { return !Interface.CapturingSaveScreenshot(g); }

    // Tab would outline this creature (Works' Outlines; the keyhole takes the same characters: stats alone also took
    // explosive barrels and other destructible props).
    internal static bool HasOutline(LayerSet owner) { return Outlines.Has(owner); }

    // --- WorldView: the world pass and the shader pass --------------------------------------------------------------------

    sealed class View { public readonly List<Layer> Drawn = new List<Layer>(), Masked = new List<Layer>(); }
    static readonly ConditionalWeakTable<object, View> Views = new ConditionalWeakTable<object, View>();     // by view.Key

    // Start of WorldView.a(DrawContext, Layer, bool shaderPass, LayerView): every layer the world pass draws, in order.
    [ThreadStatic] static bool keyholeLayer;     // the layer about to be drawn (DrawLayer) is the world pass's, with keyholes on
    internal static void Drawn(WorldView view, DrawContext context, Layer layer, bool shaderPass)
    {
        keyholeLayer = false;
        if (shaderPass || !On || layer.IsNull) return;
        var state = Views.GetOrCreateValue(view.Key);
        if (state.Drawn.Count == 0) Keyhole.Start(view, context);
        state.Drawn.Add(layer);
        if (!anyKeyhole || OutlinesOff()) return;
        try { Keyhole.Layer(layer); keyholeLayer = true; }
        catch (Exception ex) { Failed("keyhole", ex); Keyhole.Abort(); }
    }

    // WorldDraw.RouteLayer: where a layer goes. The keyhole splits the world into its own picture (Works' split) and asks
    // for floor near a hole to go onto the picture below too; other mods' requests, looks and tints combine with these.
    internal static void Route(Layer layer, LayerRoute route)
    {
        if (!keyholeLayer) return;
        keyholeLayer = false;
        try { Keyhole.Draw(layer, route); }
        catch (Exception ex) { Failed("keyhole", ex); Keyhole.Abort(); }
    }

    // WorldView.b(DrawContext, MapTile): what WorldView draws over a tile right after its floor, not as layers (the tile
    // grid when that option is on, the cgr tile renderers such as the red of transition tiles). The keyhole sends it where
    // it sent that floor (WorldDraw.RouteTileExtras).
    internal static void TileRoute(MapTile tile, LayerRoute route)
    {
        if (!On || !anyKeyhole) return;
        try { Keyhole.Tile(route); }
        catch (Exception ex) { Failed("keyhole", ex); Keyhole.Abort(); }
    }

    // WorldView's world pass, after its loop, right before it sets the screen as the target again.
    internal static void WorldDone(WorldView view, DrawContext context)
    {
        try { Keyhole.Done(); }
        catch (Exception ex) { Failed("keyhole", ex); }     // Done puts the screen back itself
    }


    static readonly System.Diagnostics.Stopwatch PassClock = System.Diagnostics.Stopwatch.StartNew();
    static long passLast;

    // Start of WorldView.b(DrawContext): the outlines to draw on the covered part. Works has already taken the outlines built only for
    // us (hidden) out of the game's pass: those are drawn on the covered part with the creature's effect, or not at
    // all. The game's own outlines (Tab, hovering, Always in combat) stay in its pass; with a fill, the covered part is
    // still filled, drawn after that pass so it's above the outline.
    internal static void BeforePass(WorldView view)
    {
        var state = Views.GetOrCreateValue(view.Key);
        state.Masked.Clear();
        if (CoveredSettings.KeyholeDebug && PassClock.ElapsedMilliseconds - passLast > 5000)
        {
            passLast = PassClock.ElapsedMilliseconds;
            var all = view.ShaderLayers;
            if (all != null)
                foreach (var kv in all)
                {
                    var sample = kv.Value.Count > 0 ? kv.Value[0] : default(Layer);
                    WallVisionMod.Note("shader pass: \"" + kv.Key + "\" x" + kv.Value.Count + (sample.IsNull ? "" : " e.g. entity " + (sample.Entity.IsNull ? "-" : sample.Entity.Key.GetType().Name) + " id " + (sample.Id ?? "-") + " at " + sample.Bounds));
                }
        }
        if (!On) return;
        foreach (var o in Outlines.All(view))
        {
            var effect = EffectFor(o.Key.Owner);
            bool drawn = effect != CoveredEffect.Off && effect != CoveredEffect.Keyhole;
            if (drawn && (o.Value || effect != CoveredEffect.Outline)) state.Masked.Add(o.Key);
        }
    }

    // End of WorldView.b(DrawContext).
    internal static void AfterPass(WorldView view, DrawContext context)
    {
        View state;
        if (!Views.TryGetValue(view.Key, out state)) return;
        try { if (state.Masked.Count > 0 && On) Draw(view, context, state); }
        catch (Exception ex) { Failed("drawing", ex); }
        finally { state.Drawn.Clear(); state.Masked.Clear(); Effects.Clear(); Characters.Clear(); outlinesOff = null; }
    }

    // --- Who is who, once per frame -------------------------------------------------------------------------------

    // Characters (walls and props are entities too). They never count as cover.
    static readonly Dictionary<LayerSet, Character> Characters = new Dictionary<LayerSet, Character>();
    internal static Character Character(LayerSet owner)
    {
        if (owner.IsNull) return null;
        Character c;
        if (Characters.TryGetValue(owner, out c)) return c;
        c = owner.Entity.IsNull ? null : owner.Entity.Character;
        Characters[owner] = c;
        return c;
    }

    // The effect chosen for a creature: the player's; hostile (the game's hostile and unfriendly attitude towards the
    // player, as eg0 colours outlines: red, orange); or other (everyone else, passive ones too).
    static readonly Dictionary<LayerSet, CoveredEffect> Effects = new Dictionary<LayerSet, CoveredEffect>();
    internal static CoveredEffect EffectFor(LayerSet owner)
    {
        if (owner.IsNull) return CoveredEffect.Off;
        CoveredEffect e;
        if (Effects.TryGetValue(owner, out e)) return e;
        Refresh();
        var character = Character(owner);
        // A character the game doesn't draw (a cutscene hides the player: its opacity 0) gets nothing either.
        e = character == null || character.Opacity <= 0.01f ? CoveredEffect.Off : character.IsPlayer ? player : Hostile(character) ? hostile : other;
        Effects[owner] = e;
        return e;
    }

    static bool Hostile(Character character) { return character.IsHostile; }

    // Character Outlines "Never": no outlines, so nothing (the keyhole included), as with Tab.
    static bool? outlinesOff;
    static bool OutlinesOff()
    {
        if (outlinesOff.HasValue) return outlinesOff.Value;
        try { outlinesOff = Outlines.GameOff; }
        catch { outlinesOff = false; }
        return outlinesOff.Value;
    }

    // --- Drawing --------------------------------------------------------------------------------------------------

    // Shared with the keyhole (which is done before this, each frame): the mask and a work target.
    internal static RenderTarget2D Mask, Work;
    static SpriteBatch batch;
    internal static Texture2D White;
    // The GPU memory the effects hold: freed when they're switched off (between frames: Tidy, from the game's update) and
    // when the mod is unloaded or reloaded. Up to three screen-sized targets (about 90 MB at 5120x1440).
    internal static void Release(bool all)
    {
        Mask?.Dispose(); Mask = null; Work?.Dispose(); Work = null;
        if (all) { batch?.Dispose(); batch = null; White?.Dispose(); White = null; dots?.Dispose(); dots = null; scratch?.Dispose(); scratch = null; }
    }
    internal static void Tidy()
    {
        Refresh();
        if (!on || Broken) { if (Mask != null || Work != null) Release(false); Keyhole.Release(false); }
        else if (!anyKeyhole) Keyhole.Release(false);
    }

    internal static void Targets(GraphicsDevice g)
    {
        Mask = Sized(g, Mask);
        Work = Sized(g, Work);
        if (White == null || White.IsDisposed) { White = new Texture2D(g, 1, 1); White.SetData(new[] { Color.White }); }
    }

    // Screen-sized; PreserveContents, as they are switched away from and back to (FNA clears DiscardContents targets then).
    internal static RenderTarget2D Sized(GraphicsDevice g, RenderTarget2D t)
    {
        int w = g.PresentationParameters.BackBufferWidth, h = g.PresentationParameters.BackBufferHeight;
        if (t != null && !t.IsDisposed && t.Width == w && t.Height == h) return t;
        t?.Dispose();
        return new RenderTarget2D(g, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
    }

    // Blends with colour and alpha blending the same way.
    // Recolours what is already in the target to one colour, keeping its alpha (premultiplied: colour x alpha).
    static readonly BlendState Recolour = new BlendState
    {
        ColorSourceBlend = Blend.DestinationAlpha, ColorDestinationBlend = Blend.Zero,
        AlphaSourceBlend = Blend.DestinationAlpha, AlphaDestinationBlend = Blend.Zero,
    };
    internal static readonly BlendState Multiply = new BlendState
    {
        ColorSourceBlend = Blend.Zero, ColorDestinationBlend = Blend.SourceAlpha,
        AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.SourceAlpha,
    };

    // Clears an area of the current target (a transparent quad, Opaque: a Clear would clear all of it).
    internal static void Clear(SpriteBatch b, Rectangle area)
    {
        b.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        b.Draw(White, area, Color.Transparent);
        b.End();
    }

    internal static Rectangle PlacedOf(Layer layer) { return layer.Bounds; }
    internal static string IdOf(Layer layer) { return layer.Id; }

    // Floor and ground: many floor tiles around a character are drawn after it. Never cover.
    internal static bool Flat(Layer layer) { return layer.IsFlat; }

    // The game's batches, begun and ended through us, so an error can close whichever is open.
    static GameBatch? gameOpen;
    static bool ownOpen;
    static void BeginGame(GameBatch game, SpriteSortMode sort, RasterizerState rasterizer, Effect effect)
    {
        game.Begin(sort, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, rasterizer, effect);
        gameOpen = game;
    }
    static void EndGame() { var g = gameOpen; gameOpen = null; if (g != null) g.Value.End(); }
    static void BeginOwn(BlendState blend, SamplerState sampler, RasterizerState rasterizer = null)
    {
        batch.Begin(SpriteSortMode.Immediate, blend, sampler, DepthStencilState.None, rasterizer ?? RasterizerState.CullNone);
        ownOpen = true;
    }
    static void EndOwn() { ownOpen = false; batch.End(); }
    internal static void BeginBatch(GameBatch game, SpriteSortMode sort, RasterizerState rasterizer) { BeginGame(game, sort, rasterizer, null); }
    // The world pass's own batch (WorldView.BeginLikeWorld), for silhouettes that must cover exactly the pixels the
    // world pass drew: a plain batch put their edges up to a pixel off (measured Dec 2 2026: 128 of 1,827 mask pixels,
    // along the edges, no whole-pixel shift better).
    static DrawContext? worldOpen;
    static void BeginWorld(WorldView view, DrawContext context) { view.BeginLikeWorld(context, null, DepthStencilState.None); worldOpen = context; }
    static void EndWorld() { var c = worldOpen; worldOpen = null; if (c != null) c.Value.EndBatch(); }

    // After an error: whichever batch we left open is closed.
    internal static void CloseOpen()
    {
        if (ownOpen) { ownOpen = false; try { batch.End(); } catch { } }
        if (gameOpen != null) { var g = gameOpen; gameOpen = null; try { g.Value.End(); } catch { } }
        if (worldOpen != null) { var c = worldOpen; worldOpen = null; try { c.Value.EndBatch(); } catch { } }
    }

    static void Draw(WorldView view, DrawContext context, View state)
    {
        var g = context.Device;
        if (!Fits(g)) return;
        int w = g.PresentationParameters.BackBufferWidth, h = g.PresentationParameters.BackBufferHeight;
        var screen = new Rectangle(0, 0, w, h);

        // Each layer's place, once (the reflection read boxes).
        var drawn = state.Drawn;
        var placed = new Rectangle[drawn.Count];
        var cover = new bool[drawn.Count];     // could cover a character: scenery, not floor, not a character
        for (int i = 0; i < drawn.Count; i++)
        {
            var layer = drawn[i];
            if (!layer.Drawable) continue;
            placed[i] = PlacedOf(layer);
            cover[i] = !Flat(layer) && Character(layer.Owner) == null;
        }
        var work = new List<KeyValuePair<Layer, List<Layer>>>();
        foreach (var o in state.Masked)
        {
            var covering = Covering(o, drawn, placed, cover);
            if (covering.Count > 0) work.Add(new KeyValuePair<Layer, List<Layer>>(o, covering));
        }
        if (work.Count == 0) return;

        Targets(g);
        if (batch == null || batch.GraphicsDevice != g) batch = new SpriteBatch(g);
        var targets = g.GetRenderTargets();
        var viewport = g.Viewport;
        var scissor = g.ScissorRectangle;
        bool clipped = scissor.X != 0 || scissor.Y != 0;     // as WorldView.b decides
        var clipState = clipped ? view.Clip : null;

        context.EndBatch();     // end whichever batch is active, as WorldView.b does before its own drawing
        try
        {
            GameBatch game = context.Batch;
            LayerShader shader = LayerShader.Find("Outline");
            var effect = shader.IsNull ? null : shader.Effect(context, view);
            int cell = Math.Max(1, (int)Math.Round(view.Zoom * Interface.PixelsPerUnit));
            foreach (var item in work)
            {
                var chosen = EffectFor(item.Key.Owner);
                bool lines = chosen == CoveredEffect.Lines, dots = chosen == CoveredEffect.Dither;
                bool fill = lines || dots || chosen == CoveredEffect.Fill;
                // Everything below stays within the creature's own area.
                var around = PlacedOf(item.Key);
                around.Inflate(8, 8);
                var area = Rectangle.Intersect(Interface.ToPixels(around), screen);
                if (area.Width <= 0 || area.Height <= 0) continue;

                // 1. Coverage: the scenery drawn after the creature, over it (with the world pass's batch, so it covers
                // the pixels the scenery did).
                g.SetRenderTarget(Mask);
                Clear(batch, area);
                BeginWorld(view, context);
                foreach (var layer in item.Value) Silhouette(context, layer);
                EndWorld();
                if (CoveredSettings.KeyholeDebug && !maskMeasured) { maskMeasured = true; MeasureMask(g, view, context, item.Value, area); }

                // 2. The outline, as the game's shader pass draws it; or the creature itself in the outline's colour.
                g.SetRenderTarget(Work);
                Clear(batch, area);
                if (fill)
                {
                    BeginWorld(view, context);     // the creature's own pixels, as the world pass drew it
                    foreach (var layer in drawn)
                        if (layer.Owner == item.Key.Owner && layer.Drawable && !NotBody(IdOf(layer))) Silhouette(context, layer);
                    EndWorld();
                    object colour;
                    var c = (colour = item.Key.ShaderParameter("OutlineColor")) is Color ? (Color)colour : Color.White;
                    BeginOwn(Recolour, SamplerState.PointClamp);
                    batch.Draw(White, area, c);
                    EndOwn();
                }
                else
                {
                    BeginGame(game, SpriteSortMode.Immediate, RasterizerState.CullNone, effect);
                    shader.SetParameters(effect, item.Key, view);
                    item.Key.DrawAsGame(context, view);
                    EndGame();
                }

                // 3. x coverage, x the pattern; erased where a keyhole is open; then onto the screen.
                BeginOwn(Multiply, SamplerState.PointClamp);
                batch.Draw(Mask, area, area, Color.White);
                EndOwn();
                if (lines) Lines(area, cell);
                else if (dots) Dots(g, area, cell);
                if (Keyhole.Holes.Count > 0)
                {
                    BeginOwn(Multiply, SamplerState.LinearClamp);
                    foreach (var hole in Keyhole.Holes) if (hole.Intersects(area)) batch.Draw(Keyhole.Erase(g), hole, Color.White);
                    EndOwn();
                }
                if (targets.Length == 0) g.SetRenderTarget(null); else g.SetRenderTargets(targets);
                g.Viewport = viewport;
                g.ScissorRectangle = scissor;
                BeginOwn(BlendState.AlphaBlend, SamplerState.PointClamp, clipState);
                batch.Draw(Work, area, area, Color.White * opacity);
                EndOwn();
            }
        }
        catch (Exception ex) { CloseOpen(); Failed("drawing", ex); }
        finally
        {
            if (targets.Length == 0) g.SetRenderTarget(null); else g.SetRenderTargets(targets);
            g.Viewport = viewport;
            g.ScissorRectangle = scissor;
            context.ResumeBatch(clipState);     // as WorldView.b ends: the normal batch again
        }
    }

    // KeyholeDebug: once per session, the fills/outlines mask (step 1) against the same silhouettes drawn again with the
    // world pass's own batch (WorldView.BeginLikeWorld, as the world pass drew the scenery on the screen), pixel by
    // pixel over the creature's area: covered pixels in each, how many differ, and the shift of the mask that matches
    // best. Both pictures are saved (WorldDraw.SavePicture). Leaves Work cleared over the area for step 2. Measured
    // Dec 2 2026 with the mask drawn by a plain batch: 128 of 1,827 pixels differed, along the edges (best shift 0,0);
    // drawn with BeginWorld it must be 0 (drawing.sh checks).
    static bool maskMeasured;
    static RenderTarget2D scratch;
    static void MeasureMask(GraphicsDevice g, WorldView view, DrawContext context, List<Layer> layers, Rectangle area)
    {
        try
        {
            g.SetRenderTarget(Work);
            Clear(batch, area);
            view.BeginLikeWorld(context, null, DepthStencilState.None);
            foreach (var layer in layers) Silhouette(context, layer);
            context.EndBatch();
            if (scratch == null || scratch.IsDisposed) scratch = new RenderTarget2D(g, 1, 1);
            g.SetRenderTarget(scratch);     // neither picture bound while it's read
            int w = area.Width, h = area.Height, n = w * h;
            var plain = new Color[n]; var world = new Color[n];
            Mask.GetData(0, area, plain, 0, n);
            Work.GetData(0, area, world, 0, n);
            Func<Color[], int> count = px => { int c = 0; foreach (var x in px) if (x.A > 8) c++; return c; };
            Func<int, int, int> differ = (dx, dy) =>
            {
                int d = 0;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int sx = x - dx, sy = y - dy;
                        bool a = sx >= 0 && sy >= 0 && sx < w && sy < h && plain[sy * w + sx].A > 8, b = world[y * w + x].A > 8;
                        if (a != b) d++;
                    }
                return d;
            };
            int same = differ(0, 0), best = same, bx = 0, by = 0;
            for (int dy = -3; dy <= 3; dy++)
                for (int dx = -3; dx <= 3; dx++) { int d = differ(dx, dy); if (d < best) { best = d; bx = dx; by = dy; } }
            WallVisionMod.Note("fillmask: area " + area + ", " + layers.Count + " covering layers; covered pixels: mask " + count(plain) + ", world batch " + count(world)
                + "; differ " + same + "; best shift " + bx + "," + by + " (mask moved by it) differs " + best);
            WorldDraw.SavePicture(WallVisionMod.Self, Mask, "fillmask-mask", area);
            WorldDraw.SavePicture(WallVisionMod.Self, Work, "fillmask-world", area);
            g.SetRenderTarget(Work);
            Clear(batch, area);
        }
        catch (Exception ex) { CloseOpen(); WallVisionMod.Note("fillmask: measuring failed: " + ex.Message); }
    }

    // Line fill: one line in three (1 on, 2 off), one world pixel high (cell screen pixels), drifting down at LineSpeed
    // world pixels a second. Drawn as rectangles.
    const double LineSpeed = 3;
    const int LineRows = 3;
    static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

    static void Lines(Rectangle area, int cell)
    {
        int period = LineRows * cell, shift = (int)(Clock.Elapsed.TotalSeconds * LineSpeed * cell) % period;
        int y = area.Y - (((area.Y - shift) % period) + period) % period;     // the first line at or above the area
        BeginOwn(Multiply, SamplerState.PointClamp);
        for (; y < area.Bottom; y += period)
        {
            batch.Draw(White, new Rectangle(area.X, y, area.Width, cell), Color.White);
            batch.Draw(White, new Rectangle(area.X, y + cell, area.Width, period - cell), Color.Transparent);
        }
        EndOwn();
    }

    // Dithered fill: spaced-out dots, two per 4x4 tile, each pattern
    // pixel one world pixel (cell screen pixels), lined up with the screen.
    static Texture2D dots;
    static void Dots(GraphicsDevice g, Rectangle area, int cell)
    {
        if (dots == null || dots.IsDisposed)
        {
            var data = new Color[16];
            for (int i = 0; i < 16; i++) data[i] = Color.Transparent;
            data[0] = Color.White; data[2 * 4 + 2] = Color.White;
            dots = new Texture2D(g, 4, 4);
            dots.SetData(data);
        }
        int tile = 4 * cell, x = area.X / tile * tile, y = area.Y / tile * tile;
        var cover = new Rectangle(x, y, area.Right - x, area.Bottom - y);
        BeginOwn(Multiply, SamplerState.PointWrap);
        batch.Draw(dots, cover, new Rectangle(x / cell, y / cell, (cover.Width + cell - 1) / cell, (cover.Height + cell - 1) / cell), Color.White);
        EndOwn();
    }

    // A creature's layers that aren't its body: the game's marker, shield and shadow (as eg0 leaves them out of highlights).
    internal static bool NotBody(string id) { return id == "marker" || id == "shield" || id == "SHD"; }

    // The scenery drawn after the creature's last layer that overlaps its outline.
    static List<Layer> Covering(Layer outlineLayer, List<Layer> drawn, Rectangle[] placed, bool[] cover)
    {
        var result = new List<Layer>();
        var owner = outlineLayer.Owner;
        if (owner.IsNull) return result;
        int last = -1;
        for (int i = 0; i < drawn.Count; i++) if (drawn[i].Owner == owner) last = i;
        if (last < 0) return result;
        var area = PlacedOf(outlineLayer);
        area.Inflate(8, 8);
        for (int i = last + 1; i < drawn.Count; i++)
            if (cover[i] && drawn[i].Owner != owner && placed[i].Intersects(area)) result.Add(drawn[i]);
        return result;
    }

    // A layer's shape in white (its own transparency kept), through the game's own draw path, as Layer.f3 draws it.
    internal static void Silhouette(DrawContext context, Layer layer)
    {
        var tint = layer.Tint;
        layer.Draw(context, Color.White * ((tint?.A ?? 255) / 255f));
    }
}

// Keyhole (a Show Covered effect for the player, hostile or other characters), after Neverwinter Nights: EE's
// "keyholing": a soft round hole, around each covered target, in the scenery standing in front of it.
// Targets: characters the game would outline (ShowCovered.HasOutline) with the Keyhole effect. See
// docs/internal/game-internals.md ("World drawing") and docs/internal/postmortems/keyhole-floor.md for why it works
// this way, and what was tried and failed.
// - Covered: a standing layer (not floor or ground, not a character, not a shadow or marker) drawn after a target over
//   its body, noted in Draw every frame and used the next frame. Frames where nobody was covered (and no hole is still
//   fading) cost nothing more.
// - Split: from the first layer after such a target, or earlier, from the first standing layer in front of last frame's
//   hole (InFront: a walking character is drawn on the tile it walks to, after the wall piece on the square it's leaving),
//   the world pass continues into a front picture: Works' split (LayerRoute.SplitHere), which switches the target and
//   restarts the world batch, so lighting, shaders and other mods' requests are unchanged.
// - Floor drawn after the split near last frame's holes goes into the picture below the split as the game draws it,
//   with its tile's extras (route.AlsoInto(front.Below)); in the front picture it only clears what's under it (Cut
//   blend), so a partly see-through floor isn't counted twice. A hole then shows the game's own floor from below.
//   Floor is never redrawn later.
// - At the end of the pass (WorldDone), for each covered target, in drawing order:
//   * cover: the standing scenery in its circle drawn after it, or before it but in front of it (InFront, by map
//     position); only scenery drawn after it opens the hole;
//   * behind: everything else drawn in the circle since the split (the target, characters, scenery behind it), redrawn
//     in order with the tint it was drawn with; under it, the screen (what came before the split, and the floor);
//   * mask: the cover's silhouettes x the hole's shape (KeyholeTransparency at the centre, fading out) x its fade-in;
//   * the front picture becomes front x (1 - mask) + behind x mask.
//   Works then puts the front picture onto the one below. Behind and mask are circle-sized.
// KeyholeSize scales the circle (100 % = 0.85 x the character's height as radius). The circles cut are kept in Holes so
// ShowCovered.Draw erases the other effects there.
static class Keyhole
{
    sealed class Target { public LayerSet Owner; public Rectangle Body; public bool HasBody; public int Last; public readonly List<Layer> Bodies = new List<Layer>(); }
    // A layer drawn after the split. Kind: 0 not drawn, 1 floor or ground, 2 standing scenery, 3 anything else.
    sealed class Drawn { public Layer Layer; public Rectangle Placed, Pixels; public byte Kind; public int Index; public Color? Tint; }
    // Last frame's hole, for the early split: its circle and the target's map depth.
    struct LastHole { public Rectangle Circle; public Vector2 Map; }

    // This pass.
    static WorldView pass; static DrawContext passContext;
    static readonly List<Target> Targets = new List<Target>();
    static Target open;                        // the target whose layers are being drawn
    static int index;                          // layers seen this pass
    static bool split, splitNext, splitNow, capturePass;
    static readonly List<Drawn> After = new List<Drawn>();
    static bool floorJustDrawn;                // a floor near a hole was drawn: its tile's extras (TileExtras) follow
    static PassPicture front;                  // the split's picture (Works'), its Below the world before it
    static RenderTarget2D intoTarget; static Vector2 intoAt;     // the target UiScaleFix maps into, and its place on screen
    // Across frames, keyed by entity (a creature's LayerSet is new every frame).
    static HashSet<object> covered = new HashSet<object>(), coveredNow = new HashSet<object>();
    static Dictionary<object, float> strength = new Dictionary<object, float>(), strengthNow = new Dictionary<object, float>();
    static List<LastHole> lastHoles = new List<LastHole>(), holesNow = new List<LastHole>();
    static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    static double lastDone;
    const float FadeSeconds = 0.2f;
    static float step, holeAlpha = 1f;
    // Drawing.
    static RenderTarget2D behind, mask;
    static SpriteBatch batch;
    static Texture2D hole, erase;
    static int holeStrength = -1;
    const int MaxRadius = 1024;     // the hole's snapshot and mask targets: a circle at most this big
    static readonly RasterizerState Clipped = new RasterizerState { ScissorTestEnable = true, CullMode = CullMode.None };
    // Colour and alpha the same: dest x source alpha, and dest x (1 - source alpha).
    static readonly BlendState Multiply = new BlendState
    {
        ColorSourceBlend = Blend.Zero, ColorDestinationBlend = Blend.SourceAlpha,
        AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.SourceAlpha,
    };
    static readonly BlendState Cut = new BlendState
    {
        ColorSourceBlend = Blend.Zero, ColorDestinationBlend = Blend.InverseSourceAlpha,
        AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.InverseSourceAlpha,
    };
    // The circles cut this frame (screen pixels), for ShowCovered.Draw to erase the covered effects there.
    internal static readonly List<Rectangle> Holes = new List<Rectangle>();

    static GraphicsDevice G { get { return passContext.Device; } }
    static Rectangle ScreenRect { get { var g = G; return new Rectangle(0, 0, g.PresentationParameters.BackBufferWidth, g.PresentationParameters.BackBufferHeight); } }
    static object Who(LayerSet owner) { return owner.Entity.Key ?? owner.Key; }
    static float Strength(LayerSet owner) { float v; return strength.TryGetValue(Who(owner), out v) ? v : 0f; }
    static bool IsTarget(LayerSet owner) { return !owner.IsNull && ShowCovered.HasOutline(owner) && ShowCovered.EffectFor(owner) == CoveredEffect.Keyhole; }

    // A piece covers a target only where its visible pixels lie over the target's (Layer.SolidOverlap, the game's sprite
    // masks), not wherever their rectangles meet: a railing along the wall behind a character, on its own row and drawn
    // after it, overlaps its rectangle but not its body, and opened a hole that cut the railing away.
    const int MinOverlap = 1;
    static int OverBody(Target t, Layer piece)
    {
        int n = 0;
        foreach (var b in t.Bodies) n += piece.SolidOverlap(b);
        return n;
    }

    // Standing in front of others: not flat, not a character, not a shadow or marker.
    static bool Standing(Layer layer)
    {
        return !ShowCovered.Flat(layer) && ShowCovered.Character(layer.Owner) == null && !ShowCovered.NotBody(layer.Id);
    }

    // Map position (b0b.d). In this view a square is nearer the camera the larger its X and Y; by map position, not by
    // the sprite's bottom edge: walls are stacked pieces, and an upper piece's sprite ends higher on screen though it
    // stands on the same square.
    static Vector2 Map(LayerSet owner)
    {
        var e = owner.IsNull ? default(MapObject) : owner.Entity;
        if (e.IsNull) return new Vector2(float.NaN);
        var d = e.MapPosition;
        return new Vector2(d.X, d.Y);
    }

    // A piece drawn before a target that still stands in front of it: in its circle, and in front by map position on
    // both axes (at least the target's square in X and in Y: X + Y alone also took pieces diagonally beside it, along a
    // wall running south-west to north-east). The target's own square counts (Floor): a walking character between
    // squares is drawn after the wall piece on the square it's leaving, which stands in front of it.
    static bool InFront(Layer layer, Rectangle pixels, Rectangle circle, Vector2 at)
    {
        if (!pixels.Intersects(circle) || float.IsNaN(at.X)) return false;
        var own = Map(layer.Owner);
        if (float.IsNaN(own.X)) return false;
        return own.X > (float)Math.Floor(at.X) - 0.01f && own.Y > (float)Math.Floor(at.Y) - 0.01f;
    }

    // While a front tile (or behind, or the mask) is the render target, UiScaleFix draws the screen's pixels shifted by
    // its place.
    internal static void Into(InterfacePlace place)
    {
        if (intoTarget == null || passContext.IsNull) return;
        var targets = G.GetRenderTargets();
        if (targets.Length > 0 && targets[0].RenderTarget == intoTarget) place.From = intoAt;
    }

    static Rectangle Circle(Target t, out Rectangle round)
    {
        var p = Interface.ToPixels(t.Body);
        int radius = Math.Max(16, (int)(p.Height * 0.85f * CoveredSettings.KeyholeSize / 100f));
        radius = Math.Min(radius, MaxRadius);
        round = new Rectangle(p.Center.X - radius, p.Center.Y - radius, radius * 2, radius * 2);
        return Rectangle.Intersect(round, ScreenRect);
    }

    // --- The world pass ---------------------------------------------------------------------------------------------

    // First layer of a world pass.
    internal static void Start(WorldView view, DrawContext context)
    {
        pass = view; passContext = context;
        capturePass = Interface.CapturingSaveScreenshot(G);
        Targets.Clear(); After.Clear(); Holes.Clear();
        if (!capturePass) coveredNow.Clear();
        open = null; index = 0; split = false; splitNext = false; splitNow = false; front = null; intoTarget = null;
        floorJustDrawn = false;
    }

    // Every world layer, in drawing order (ShowCovered.Drawn), before it's drawn.
    internal static void Layer(Layer layer)
    {
        int i = index++;
        var owner = layer.Owner;
        if (open != null && open.Owner == owner) { Grow(open, layer, i); return; }
        if (open != null)
        {
            if (!split && open.HasBody && (covered.Contains(Who(open.Owner)) || Strength(open.Owner) > 0f)) splitNext = true;
            open = null;
        }
        if (IsTarget(owner))
        {
            open = Targets.Find(x => x.Owner == owner);
            if (open == null) { open = new Target { Owner = owner }; Targets.Add(open); }
            Grow(open, layer, i);
            return;
        }
        if (split || (!splitNext && !InFrontOfLastHole(layer))) return;
        if (Interface.CapturingSaveScreenshot(G)) return;     // the save picture: no keyhole (its mapping is the picture's)
        splitNow = true;     // asked for in this layer's route (Draw)
    }

    static bool InFrontOfLastHole(Layer layer)
    {
        if (lastHoles.Count == 0 || !layer.Drawable || layer.ShaderName != null || !Standing(layer)) return false;
        var pixels = Interface.ToPixels(layer.Bounds);
        foreach (var h in lastHoles) if (InFront(layer, pixels, h.Circle, h.Map)) return true;
        return false;
    }

    static void Grow(Target t, Layer layer, int i)
    {
        t.Last = i;
        if (ShowCovered.NotBody(layer.Id)) return;     // the body only: not the shadow or markers
        var r = layer.Bounds;
        t.Bodies.Add(layer);
        t.Body = t.HasBody ? Rectangle.Union(t.Body, r) : r;
        t.HasBody = true;
    }

    static void WorldBatch(DepthStencilState depth) { WorldBatch(depth, BlendState.AlphaBlend); }
    static void WorldBatch(DepthStencilState depth, BlendState blend)
    {
        pass.BeginWorldBatch(passContext, SpriteSortMode.Deferred, blend, SamplerState.PointClamp, depth, Clipped);
    }

    // Only floor near a hole needs the copy below (each copy costs a target switch and two batch restarts). Last frame's
    // holes, a floor tile's size around them: a new hole fades in from 0, so its first frame doesn't need one.
    static bool NearHole(Rectangle pixels)
    {
        foreach (var h in lastHoles)
        {
            var r = h.Circle;
            r.Inflate(r.Width / 2, r.Height / 4);
            if (r.Intersects(pixels)) return true;
        }
        return false;
    }

    // ShowCovered.Route: notes covered targets; splits the world into the front picture when Layer asked for it; floor
    // near a hole also into the picture below.
    internal static void Draw(Layer layer, LayerRoute route)
    {
        bool drawable = layer.Drawable;
        var placed = drawable ? layer.Bounds : Rectangle.Empty;
        if (!capturePass && drawable && Targets.Count > 0 && (open == null || open.Owner != layer.Owner) && layer.ShaderName == null)
        {
            bool standing = false, checkedStanding = false;
            foreach (var t in Targets)
            {
                if (t == open || !t.HasBody || !t.Body.Intersects(placed)) continue;
                if (!checkedStanding) { standing = Standing(layer); checkedStanding = true; }
                if (!standing) break;
                if (OverBody(t, layer) >= MinOverlap) coveredNow.Add(Who(t.Owner));
            }
        }
        if (splitNow)
        {
            splitNow = false;
            front = route.SplitHere();
            split = front != null;
            if (split && loggedSplit++ == 0) WallVisionMod.Note("keyhole: front picture " + ScreenRect.Width + "x" + ScreenRect.Height);
        }
        if (!split) return;

        var pixels = Interface.ToPixels(placed);
        pixels.Inflate(2, 2);
        bool floor = drawable && ShowCovered.Flat(layer);
        byte kind = !drawable ? (byte)0 : floor ? (byte)1 : Standing(layer) ? (byte)2 : (byte)3;
        After.Add(new Drawn { Layer = layer, Placed = placed, Pixels = pixels, Kind = kind, Index = index - 1, Tint = drawable ? layer.Tint : null });
        floorJustDrawn = floor && layer.ShaderName == null && NearHole(pixels);
        if (floorJustDrawn)
        {
            // Into the picture below as drawn; in the front picture it only clears what's under it (Cut: front x (1 - its
            // alpha)). Drawn normally there too, a partly see-through floor counted twice once the front went over it.
            route.Hide();
            route.AlsoInto(front.Below);
            route.AlsoInto(front, Cut);
        }
    }
    static int loggedSplit;

    // A layer drawn again, from its sprite as drawn: chf.avw without avv.
    static void Again(Layer layer, DrawContext context)
    {
        layer.Draw(context, layer.Tint ?? Color.White);
    }

    // ShowCovered.TileRoute: after a floor that went below the split, its tile's extras go only there (also into the front,
    // a see-through overlay such as transition red counted twice).
    internal static void Tile(LayerRoute route)
    {
        if (!split || !floorJustDrawn) return;
        floorJustDrawn = false;
        route.Hide();
        route.AlsoInto(front.Below);
    }

    // WorldView's world pass, after its loop (the world batch has been ended), right before it sets the screen again.
    internal static void Done()
    {
        open = null;
        if (capturePass) { Reset(); return; }     // the save picture's extra pass: leaves the holes' state alone
        var swap = covered; covered = coveredNow; coveredNow = swap; coveredNow.Clear();
        double now = clock.Elapsed.TotalSeconds;
        step = (float)Math.Max(0, Math.Min(0.1, now - lastDone)) / FadeSeconds;
        lastDone = now;
        try
        {
            if (split) CutHoles();
        }
        catch
        {
            // Close our own batch and the world batch if a cut had begun it again (Works and the game go on from here).
            try { batch?.End(); } catch { }
            try { passContext.EndBatch(); } catch { }
            intoTarget = null;
            throw;
        }
        finally
        {
            var s = strength; strength = strengthNow; strengthNow = s; strengthNow.Clear();
            var h = lastHoles; lastHoles = holesNow; holesNow = h; holesNow.Clear();
            Reset();
        }
    }

    // KeyholeDebug=1 in its settings (config\WallVision.ini): every few seconds, each layer in a hole with whether it was cut and why.
    static readonly System.Diagnostics.Stopwatch DebugClock = System.Diagnostics.Stopwatch.StartNew();
    static long debugLast;
    static bool debugNow;

    // KeyholeDebug=2: once, 30 s in, the pictures of one frame as PNGs (Works' WorldDraw.SavePicture: drawdumps\
    // WallVision-keyhole-*.png in Works' folder).
    static bool dumped;
    static bool DumpNow { get { return CoveredSettings.KeyholeDumps && !dumped && DebugClock.ElapsedMilliseconds > 30000; } }
    static void Dump(string name, Texture2D t, Rectangle? part = null)
    {
        var file = WorldDraw.SavePicture(WallVisionMod.Self, t, "keyhole-" + name, part);
        if (file == null) WallVisionMod.Note("dump " + name + " failed (UnderRailWorks.log says why)");
    }

    static void CutHoles()
    {
        debugNow = CoveredSettings.KeyholeDebug && DebugClock.ElapsedMilliseconds - debugLast > 5000;
        if (debugNow) debugLast = DebugClock.ElapsedMilliseconds;
        bool tracing = WorldDraw.Tracing;     // works.drawtrace: each decision into the trace, after the frame's layers
        bool dump = DumpNow && Targets.Count > 0;
        if (dump) Dump("1-front-before", front.Target);
        var g = G;
        if (batch == null || batch.GraphicsDevice != g) batch = new SpriteBatch(g);
        Targets.Sort((a, b) => a.Last.CompareTo(b.Last));
        foreach (var t in Targets)
        {
            if (!t.HasBody) continue;
            Rectangle round, circle = Circle(t, out round);
            if (circle.Width <= 0 || circle.Height <= 0) continue;
            var at = Map(t.Owner);
            var cover = new List<Layer>();
            var rest = new List<Drawn>();
            bool covered = false;
            foreach (var d in After)
            {
                if (d.Kind == 0 || d.Kind == 1 || !d.Pixels.Intersects(circle)) continue;     // floor: on the screen
                bool after = d.Index > t.Last;
                bool c = d.Kind == 2 && d.Layer.Owner != t.Owner && (after || InFront(d.Layer, d.Pixels, circle, at));
                // Only what's drawn after the target opens a hole: a piece on its own row beside it (InFront) overlaps its
                // sprite while walking along the front of a wall, and opened a hole there.
                int over = c && after && d.Placed.Intersects(t.Body) ? OverBody(t, d.Layer) : -1;
                if (c) { cover.Add(d.Layer); if (over >= MinOverlap) covered = true; }
                else rest.Add(d);
                if (tracing)
                    WorldDraw.Trace(WallVisionMod.Self, "keyhole (target's last layer " + t.Last + "): layer " + d.Index + " " + (c ? "CUT" : "kept") + " (" + (d.Kind == 2 ? "standing scenery" : "kind " + d.Kind)
                        + (after ? ", after the target" : ", before the target") + ") screen " + d.Pixels.X + "," + d.Pixels.Y + " " + d.Pixels.Width + "x" + d.Pixels.Height + (over >= 0 ? ", over its body " + over : ""));
                if (debugNow)
                {
                    var own = Map(d.Layer.Owner);
                    var tex = d.Layer.SpriteKind;
                    WallVisionMod.Note("keyhole layer " + d.Index + " (target last " + t.Last + ") kind " + d.Kind + " " + (c ? "CUT" : "kept")
                        + " map " + own.X.ToString("0.##") + "," + own.Y.ToString("0.##") + " (target " + at.X.ToString("0.##") + "," + at.Y.ToString("0.##") + ")"
                        + " id " + (d.Layer.Id ?? "-") + " tex " + tex + " px " + d.Pixels + " entity " + (d.Layer.Entity.IsNull ? "-" : d.Layer.Entity.Key.GetType().Name)
                        + (d.Layer.Owner == t.Owner ? " (target's own)" : "") + (over >= 0 ? " over body " + over : ""));
                }
            }
            if (debugNow) WallVisionMod.Note("keyhole circle " + circle + " cover " + cover.Count + " rest " + rest.Count);
            // Ease in while covered, out after; a fading-out hole is still cut.
            float alpha = Math.Max(0f, Math.Min(1f, Strength(t.Owner) + (covered ? step : -step)));
            if (alpha <= 0f) continue;
            strengthNow[Who(t.Owner)] = alpha;
            holesNow.Add(new LastHole { Circle = circle, Map = at });
            holeAlpha = alpha;
            Cut1(g, rest, cover, round, circle);
            if (dump)
            {
                Dump("2-mask", mask, new Rectangle(0, 0, circle.Width, circle.Height));
                Dump("3-behind", behind, new Rectangle(0, 0, circle.Width, circle.Height));
                Dump("4-front-after", front.Target, circle);
                WallVisionMod.Note("dumped keyhole pictures, circle " + circle);
                dumped = true;
            }
            Holes.Add(round);
        }
        intoTarget = null;     // Works puts the front picture onto the one below
    }

    internal static void Release(bool all)
    {
        if (split) return;     // never in the middle of a pass (Tidy and Unload run between frames)
        behind?.Dispose(); behind = null; mask?.Dispose(); mask = null;
        if (all) { batch?.Dispose(); batch = null; hole?.Dispose(); hole = null; holeStrength = -1; erase?.Dispose(); erase = null; covered.Clear(); strength.Clear(); lastHoles.Clear(); }
    }

    static void Reset()
    {
        split = false; splitNow = false; front = null; intoTarget = null; open = null; Targets.Clear(); After.Clear();
        pass = default(WorldView); passContext = default(DrawContext);     // the last map's view isn't kept alive (main menu)
    }

    // After an error: forget this pass (Works keeps the targets and batches right; the split's picture still goes onto
    // the one below, so the frame looks as without holes).
    internal static void Abort()
    {
        intoTarget = null;
        Reset();
    }

    // --- One hole -------------------------------------------------------------------------------------------------

    static void Into(RenderTarget2D t, Rectangle area)
    {
        var g = G;
        g.Textures[0] = null;
        g.SetRenderTarget(t);
        g.ScissorRectangle = new Rectangle(0, 0, area.Width, area.Height);
        intoTarget = t; intoAt = new Vector2(area.X, area.Y);
    }

    // destination x source alpha (colour and alpha alike).
    static readonly BlendState ByAlpha = new BlendState
    {
        ColorSourceBlend = Blend.Zero, ColorDestinationBlend = Blend.SourceAlpha,
        AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.SourceAlpha,
    };

    static void Cut1(GraphicsDevice g, List<Drawn> rest, List<Layer> cover, Rectangle round, Rectangle circle)
    {
        behind = Sized(g, behind, circle.Width, circle.Height, true);
        mask = Sized(g, mask, circle.Width, circle.Height, true);
        var size = new Rectangle(0, 0, circle.Width, circle.Height);
        var local = new Rectangle(round.X - circle.X, round.Y - circle.Y, round.Width, round.Height);

        // Behind: the rest, in order, with the tint each was drawn with (WorldView fades layers flagged Layer.q after drawing
        // them, for its own second pass).
        Into(behind, circle);
        g.Clear(Color.Transparent);
        if (rest.Count > 0)
        {
            WorldBatch(DepthStencilState.Default);
            foreach (var d in rest)
            {
                var drawnTint = d.Layer.Tint;
                d.Layer.SetTint(d.Tint);
                try { if (d.Layer.IsPlainSprite) d.Layer.DrawAsGame(passContext, pass); else Again(d.Layer, passContext); }     // characters: no by8 rebuild
                finally { d.Layer.SetTint(drawnTint); }
            }
            passContext.EndBatch();
        }

        // Mask: the cover's silhouettes, four times (a sprite's soft edge pixels, alpha a, count as almost fully covered:
        // 1 - (1 - a)^4; once, the edges of what stands in front still showed at 100%), x the hole x its fade-in. Drawn
        // with the world pass's own batch (lighting shader and transform), so each silhouette covers exactly the pixels
        // its sprite did: a plain batch rounds positions differently, up to a game unit off, which left the very edge
        // of walls (their top highlight) uncut at any transparency. Only the mask's alpha is used (the shader tints it).
        Into(mask, circle);
        g.Clear(Color.Transparent);
        WorldBatch(DepthStencilState.None);
        for (int n = 0; n < 4; n++)
            foreach (var layer in cover) ShowCovered.Silhouette(passContext, layer);
        passContext.EndBatch();
        g.ScissorRectangle = size;
        batch.Begin(SpriteSortMode.Immediate, Multiply, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
        batch.Draw(Hole(g), local, Color.White * holeAlpha);
        batch.End();

        // Behind x mask; then in the front picture: front x (1 - mask) + behind x mask (premultiplied: Cut, then Additive).
        Into(behind, circle);
        batch.Begin(SpriteSortMode.Immediate, ByAlpha, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        batch.Draw(mask, size, size, Color.White);
        batch.End();
        g.Textures[0] = null;
        g.SetRenderTarget(front.Target);
        g.ScissorRectangle = new Rectangle(0, 0, front.Target.Width, front.Target.Height);
        intoTarget = null;
        batch.Begin(SpriteSortMode.Immediate, Cut, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        batch.Draw(mask, circle, size, Color.White);
        batch.End();
        batch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        batch.Draw(behind, circle, size, Color.White);
        batch.End();
    }

    // PreserveContents: these are switched away from and back to, and FNA clears DiscardContents targets then.
    static RenderTarget2D Sized(GraphicsDevice g, RenderTarget2D t, int w, int h, bool atLeast)
    {
        if (t != null && !t.IsDisposed && (atLeast ? t.Width >= w && t.Height >= h : t.Width == w && t.Height == h)) return t;
        t?.Dispose();
        return new RenderTarget2D(g, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
    }

    // Alpha = how much of what stands in front is removed: KeyholeTransparency at the centre, falling smoothly to 0 at
    // the edge.
    static Texture2D Hole(GraphicsDevice g)
    {
        int strengthSetting = CoveredSettings.KeyholeTransparency;
        if (hole != null && !hole.IsDisposed && holeStrength == strengthSetting) return hole;
        hole?.Dispose();
        float see = strengthSetting / 100f;
        hole = Round(g, t => see * (1 - t));
        holeStrength = strengthSetting;
        return hole;
    }

    // Alpha = how much of a covered effect stays: 0 at the centre, rising smoothly to 1 at the edge (the hole's shape).
    internal static Texture2D Erase(GraphicsDevice g)
    {
        if (erase != null && !erase.IsDisposed) return erase;
        erase = Round(g, t => t);
        return erase;
    }

    // A round texture: value(t), t = 0 inside 55 % of the radius rising smoothly to 1 at the edge.
    static Texture2D Round(GraphicsDevice g, Func<float, float> value)
    {
        const int size = 128;
        var data = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2 - 1, dy = (y + 0.5f) / size * 2 - 1;
                float t = Math.Max(0f, Math.Min(1f, ((float)Math.Sqrt(dx * dx + dy * dy) - 0.55f) / 0.45f));
                float v = value(t * t * (3 - 2 * t));
                data[y * size + x] = new Color(v, v, v, v);
            }
        var texture = new Texture2D(g, size, size);
        texture.SetData(data);
        return texture;
    }
}
