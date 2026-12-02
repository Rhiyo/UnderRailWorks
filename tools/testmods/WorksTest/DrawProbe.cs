// WorksTest: the drawing API under test (tools/smoketest/drawing.sh).
//   wt.drawprobe [frames]: for that many frames (default 120) every drawing event is handled and every member of every
//     handle it gets is read; every 7th plain floor layer is drawn by the probe the game's way (DrawLayer taken over)
//     and every 5th tile's extras also copied into the probe's own picture (RouteTileExtras). Then one line:
//     "drawprobe: ..." with counts and errors.
//     Also (Dec 2 2026, the handles Wall Vision uses): LayerStart.ShaderPass, Layer.SetTint (its own tint back),
//     LayerSet ==/!=/Key, Outlines.Has, Character.Opacity, Layer.SolidOverlap once a frame, PassPicture.Below,
//     WorldView.Key, Outlines.GameOff, and after the shader pass DrawContext.EndBatch / ResumeBatch, GameBatch.Begin /
//     End (plain and with the Outline shader's effect, LayerShader.Effect / SetParameters), WorldView.BeginWorldBatch,
//     all drawing nothing. WorldDraw.InterfaceOffset handled without setting From.
//   wt.drawthrow: the next DrawLayer handler call throws: Works must stop WorksTest's drawing and the game go on.
//   wt.drawcompose [frames]: the composing drawing parts alongside Wall Vision's keyhole: characters tinted
//     (LayerColor), tiles around the player marked (TileMarks, both styles), every 3rd standing plain sprite drawn by
//     WorksTest's look (DrawLayer, into whatever is set), World.ToScreen/TileBounds checked against the player's
//     ScreenBounds; characters' bodies copied into WorksTest's own picture and their shadows hidden (RouteLayer), also
//     while Wall Vision's keyhole has split the world. Then "drawcompose: ..." with the copies and the lit pixels of
//     that picture. works.drawstats shows whether the looks and marks reached Wall Vision's split picture.
//   wt.ppmap [frames]: a PostProcess effect drawing nothing that logs where WorldPicture.ToPixels puts the player
//     (relative to the picture's size) in the screen's picture and then in a save screenshot's (a quicksave meanwhile,
//     F5: SaveGames.SaveNow takes no screenshot): the same place, the screenshot being the screen's 16:9 centre
//     ("ppmap: ... off by 0.00x").
//   wt.drawbadlook: a DrawLayer look that switches the render target: Works must stop it (and WorksTest's drawing).
//   wt.drawdebug: the debugging and world-batch helpers: a 16x8 picture of a known colour saved with
//     WorldDraw.SavePicture (read back from the PNG), then at the next WorldDone WorldView.BeginLikeWorld begun and
//     ended and, while a works.drawtrace records, a WorldDraw.Trace line. Then "drawdebug: ...".
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnderRailWorks;

public sealed partial class WorksTest
{
    int probeFrames, probeLeft, probeErrors, probeLayers, probeFlat, probeCharacters, probeOutlined, probeReplaced, probeTiles, probeTilesOwn,
        probeDone, probePasses, probeOutlines, probeHidden, probeShaderLayers, probeDrawable,
        probeShaderPassLayers, probeOwnersOutlined, probeOverlaps, probeBatchCycles, probeBelow, probeViews;
    Layer probeLastBody; bool probeOverlapDone;
    float probeZoom; string probeFirstError; bool throwNext, probeOn;
    readonly HashSet<string> probeKinds = new HashSet<string>(), probeIds = new HashSet<string>();
    readonly HashSet<object> probeEntities = new HashSet<object>();

    void ProbeError(string where, Exception ex) { probeErrors++; if (probeFirstError == null) probeFirstError = where + ": " + ex.GetType().Name + ": " + ex.Message; }
    int debugFrames; string debugSaved;

    void DrawDebugTest()
    {
        Commands.Add(this, "wt.drawdebug", "wt.drawdebug: (tests) WorldDraw.SavePicture, WorldView.BeginLikeWorld and WorldDraw.Trace", a =>
        {
            debugSaved = null;
            debugFrames = 30;     // long enough to meet a works.drawtrace started in the same step
            return "at the next WorldDone";
        });
        bool begun = false, traced = false;
        WorldDraw.WorldDone.Add(this, e =>
        {
            if (debugFrames <= 0) return;
            if (debugSaved == null) debugSaved = SaveTestPicture(e.Context.Device);
            try
            {
                if (!begun) { e.View.BeginLikeWorld(e.Context); e.Context.EndBatch(); begun = true; }
                if (WorldDraw.Tracing && !traced) { WorldDraw.Trace(this, "drawdebug: a line from WorksTest at WorldDone"); traced = true; }
            }
            catch (Exception ex) { Log.Info("drawdebug: error at WorldDone: " + ex.Message); debugFrames = 1; }
            if (--debugFrames > 0 && !traced) return;
            debugFrames = 0;
            Log.Info("drawdebug: picture " + debugSaved + ", like-world batch begun and ended " + begun + ", traced " + traced);
            begun = traced = false;
        });
    }

    // A 16x8 picture of one colour through WorldDraw.SavePicture, then read back from the PNG.
    string SaveTestPicture(GraphicsDevice device)
    {
        try
        {
            using (var picture = new Texture2D(device, 16, 8))
            {
                var px = new Color[16 * 8];
                for (int i = 0; i < px.Length; i++) px[i] = new Color(10, 20, 30, 255);
                picture.SetData(px);
                var path = WorldDraw.SavePicture(this, picture, "drawdebug");
                if (path == null) return "null";
                using (var f = System.IO.File.OpenRead(path))
                using (var back = Texture2D.FromStream(device, f))
                {
                    var got = new Color[back.Width * back.Height];
                    back.GetData(got);
                    return System.IO.Path.GetFileName(path) + " (" + back.Width + "x" + back.Height + ", pixel " + got[0].R + "/" + got[0].G + "/" + got[0].B + "/" + got[0].A + ")";
                }
            }
        }
        catch (Exception ex) { return "error " + ex.Message; }
    }

    int composeLeft, composeTinted, composeLooks, composeErrors, composeCopies, composeCopiesInSplit, composeHidden, composeLit; string composeError; bool badLook;
    TileMarks composeFill, composeEdge; RenderTarget2D badTarget;

    int ppLeft; Vector2? ppScreen; int ppW, ppH;
    void DrawProbe()
    {
        // wt.ppmap: WorldPicture.ToPixels in the screen's picture and in the save screenshot's (a quicksave while it runs).
        Commands.Add(this, "wt.ppmap", "wt.ppmap [frames]: logs WorldPicture.ToPixels of the player in the screen's picture and in a save screenshot's", a =>
        {
            ppLeft = a.Length > 0 ? int.Parse(a[0]) : 600; ppScreen = null;
            Commands.CloseConsole();
            return "ppmap for " + ppLeft + " frames";
        });
        WorldDraw.PostProcess.Add(this, picture =>
        {
            if (ppLeft <= 0 || World.Player == null) return false;
            ppLeft--;
            var at = picture.ToPixels(World.Player.Position);
            var tile = World.TileBounds(new Point((int)Math.Floor(World.Player.Position.X), (int)Math.Floor(World.Player.Position.Y)));
            if (at == null || tile == null) return false;
            var r = picture.ToPixels(tile.Value);
            if (!picture.ForSaveScreenshot) { ppScreen = new Vector2(at.Value.X / picture.Width, at.Value.Y / picture.Height); ppW = picture.Width; ppH = picture.Height; return false; }
            if (ppScreen == null) return false;
            float dx = Math.Abs(at.Value.X / picture.Width - ppScreen.Value.X), dy = Math.Abs(at.Value.Y / picture.Height - ppScreen.Value.Y);
            Log.Info("ppmap: screen " + ppW + "x" + ppH + " at " + ppScreen.Value.X.ToString("0.000") + "," + ppScreen.Value.Y.ToString("0.000") + "; save screenshot " + picture.Width + "x" + picture.Height
                + " at " + (at.Value.X / picture.Width).ToString("0.000") + "," + (at.Value.Y / picture.Height).ToString("0.000") + ", tile " + r.Width + "x" + r.Height + "; off by " + Math.Max(dx, dy).ToString("0.000"));
            ppLeft = 0;
            return false;
        });
        composeFill = new TileMarks(this); composeEdge = new TileMarks(this) { Style = TileMarkStyle.Outline };
        Commands.Add(this, "wt.drawcompose", "wt.drawcompose [frames]: tints, tile marks and a layer look alongside Wall Vision, then log a summary", a =>
        {
            composeLeft = a.Length > 0 ? int.Parse(a[0]) : 120;
            composeTinted = composeLooks = composeErrors = composeCopies = composeCopiesInSplit = composeHidden = composeLit = 0; composeError = null;
            var at = World.Player.Position;
            int px = (int)Math.Floor(at.X), py = (int)Math.Floor(at.Y);
            var ring = new List<Point>(); var edge = new List<Point>();
            for (int y = py - 4; y <= py + 4; y++) for (int x = px - 4; x <= px + 4; x++) { int d = Math.Abs(x - px) + Math.Abs(y - py); if (d >= 2 && d <= 4) ring.Add(new Point(x, y)); else if (d == 5) edge.Add(new Point(x, y)); }
            for (int x = px - 5; x <= px + 5; x++) edge.Add(new Point(x, py + 5));
            composeFill.Replace(ring, new Color(40, 220, 255) * 0.7f);
            composeEdge.Replace(edge, Color.Yellow);
            if (composeFill.Count != ring.Count || !composeFill.Has(ring[0])) composeErrors++;
            Commands.CloseConsole();
            return "composing " + composeLeft + " frames";
        });
        // Added when run (after wt.drawthrow has stopped WorksTest's other drawing handlers).
        Commands.Add(this, "wt.drawbadlook", "wt.drawbadlook: a DrawLayer look that switches the render target (Works must stop it)", a =>
        {
            badLook = true;
            WorldDraw.DrawLayer.Add(this, e =>
            {
                if (!badLook || !e.Layer.Drawable) return false;
                badLook = false;
                Log.Info("drawbadlook: switching the render target now");
                if (badTarget == null) badTarget = new RenderTarget2D(e.Context.Device, 16, 16);
                e.Context.Device.SetRenderTarget(badTarget);
                e.Layer.Draw(e.Context, Color.White);
                return true;
            });
            Commands.CloseConsole();
            return "bad look on";
        });
        WorldDraw.LayerColor.Add(this, e =>
        {
            if (composeLeft <= 0) return;
            var c = e.Layer.Entity.Character;
            if (c == null || e.Layer.Id == "SHD" || e.Layer.Id == "marker") return;
            e.Color = new Color(e.Color.R, (byte)(e.Color.G * 0.55f), (byte)(e.Color.B * 0.55f), e.Color.A);
            composeTinted++;
        });
        WorldDraw.RouteLayer.Add(this, e =>
        {
            if (composeLeft <= 0 || !e.Layer.Drawable || e.Layer.Entity.Character == null) return;
            if (e.Layer.Id == "SHD") { e.Hide(); composeHidden++; return; }
            if (e.Layer.Id == "marker" || e.Layer.ShaderName != null) return;
            e.AlsoInto(WorldDraw.Picture(this, "glow"));
            composeCopies++;
            if (e.Current.IsSplit) composeCopiesInSplit++;
        });
        int standingSeen = 0;
        WorldDraw.DrawLayer.Add(this, e =>
        {
            if (composeLeft <= 0 || e.Layer.IsFlat || !e.Layer.IsPlainSprite || e.Layer.ShaderName != null || (++standingSeen % 3) != 0) return false;
            e.Layer.Draw(e.Context, e.Layer.Tint ?? Color.White);     // the sprite as the game would, by the mod: into whatever is set
            composeLooks++;
            return true;
        });
        WorldDraw.WorldDone.Add(this, e =>
        {
            if (composeLeft <= 0) return;
            try
            {
                var p = World.Player; var b = p == null ? null : p.ScreenBounds; var feet = p == null ? null : World.ToScreen(p.Position);
                var at = p.Position; var tile = World.TileBounds(new Point((int)Math.Floor(at.X), (int)Math.Floor(at.Y)));
                if (b != null && feet != null && tile != null)
                {
                    var r = b.Value; r.Inflate(r.Width / 2, r.Height / 2);
                    if (!r.Contains((int)feet.Value.X, (int)feet.Value.Y)) throw new InvalidOperationException("ToScreen " + feet.Value + " far from the player's bounds " + b.Value);
                    if (!tile.Value.Contains((int)feet.Value.X, (int)feet.Value.Y)) throw new InvalidOperationException("ToScreen " + feet.Value + " outside its tile " + tile.Value);
                }
            }
            catch (Exception ex) { composeErrors++; if (composeError == null) composeError = ex.Message; }
            if (--composeLeft > 0) return;
            composeFill.Clear(); composeEdge.Clear();
            try
            {
                var glow = WorldDraw.Picture(this, "glow");
                if (glow.DrawnThisFrame && glow.Target != null)
                {
                    var px = new Color[glow.Target.Width * glow.Target.Height];
                    glow.Target.GetData(px);
                    for (int i = 0; i < px.Length; i += 7) if (px[i].A > 0) composeLit++;
                }
            }
            catch (Exception ex) { composeErrors++; if (composeError == null) composeError = "glow: " + ex.Message; }
            Log.Info("drawcompose: tinted " + composeTinted + ", looks " + composeLooks + ", copies " + composeCopies + " (during a split " + composeCopiesInSplit + "), shadows hidden " + composeHidden
                + ", glow pixels " + composeLit + ", errors " + composeErrors + (composeError == null ? "" : " (first: " + composeError + ")"));
        });
        Commands.Add(this, "wt.drawprobe", "wt.drawprobe [frames]: exercise the drawing API for that many frames, then log a summary", a =>
        {
            probeFrames = probeLeft = a.Length > 0 ? int.Parse(a[0]) : 120;
            probeShaderPassLayers = probeOwnersOutlined = probeOverlaps = probeBatchCycles = probeBelow = probeViews = 0;
            probeErrors = probeLayers = probeFlat = probeCharacters = probeOutlined = probeReplaced = probeTiles = probeTilesOwn = probeDone = probePasses = probeOutlines = probeHidden = probeShaderLayers = probeDrawable = 0;
            probeFirstError = null; probeKinds.Clear(); probeIds.Clear(); probeEntities.Clear();
            probeOn = true;
            Commands.CloseConsole();
            return "probing " + probeFrames + " frames";
        });
        Commands.Add(this, "wt.crowd", "wt.crowd <n> <blueprint> [radius]: n neutral characters on free tiles around the player (some behind scenery)", a =>
        {
            int n = int.Parse(a[0]), r = a.Length > 2 ? int.Parse(a[2]) : 8, made = 0;
            var at = World.Player.Position;
            var tiles = World.FreeTilesNear((int)at.X, (int)at.Y, r).Where(t => Math.Abs(t.X - (int)at.X) + Math.Abs(t.Y - (int)at.Y) > 2).ToList();
            var rnd = new Random(7);
            foreach (var t in tiles.OrderBy(x => rnd.Next()).Take(n)) { var c = World.Spawn(a[1], t.X, t.Y, Side.Neutral); if (c != null) made++; }
            Log.Info("crowd: " + made + " of " + n + " from " + tiles.Count + " free tiles");
            return "crowd " + made;
        });
        Commands.Add(this, "wt.drawthrow", "wt.drawthrow: WorksTest's next DrawLayer handler throws", a => { throwNext = true; Commands.CloseConsole(); return "throwing next"; });

        WorldDraw.LayerStarting.Add(this, ev =>
        {
            if (!probeOn) return;
            try
            {
                probeLayers++;
                if (ev.View.IsNull || ev.Context.IsNull || ev.Layer.IsNull) throw new InvalidOperationException("a null handle");
                var b = ev.Layer.Bounds; var s = ev.Layer.Source; var t = ev.Layer.Tint; var r = ev.Layer.Rotation; var f = ev.Layer.Flip;
                var px = Interface.ToPixels(b);
                if (b.Width < 0 || b.Height < 0 || px.Width < 0 || float.IsNaN(r)) throw new InvalidOperationException("odd bounds " + b + " / " + px);
                if (ev.Layer.Drawable) probeDrawable++;
                if (ev.ShaderPass) probeShaderPassLayers++;
                var tint0 = ev.Layer.Tint; ev.Layer.SetTint(tint0);     // the same tint back: nothing changes
                if (ev.Layer.Tint != tint0) throw new InvalidOperationException("SetTint changed " + tint0 + " to " + ev.Layer.Tint);
                if (ev.Layer.IsFlat) probeFlat++;
                var id = ev.Layer.Id; if (id != null) probeIds.Add(id);
                probeKinds.Add(ev.Layer.SpriteKind);
                var plain = ev.Layer.IsPlainSprite; var shader = ev.Layer.ShaderName; var param = ev.Layer.ShaderParameter("OutlineColor");
                var owner = ev.Layer.Owner;
                if (!owner.IsNull)
                {
                    if (owner.HasOutline) probeOutlined++;
                    if (Outlines.Has(owner)) probeOwnersOutlined++;
                    if (!(owner == ev.Layer.Owner) || owner != ev.Layer.Owner || owner.Key == null) throw new InvalidOperationException("layer set equality / key");
                    var e = owner.Entity;
                    if (!e.IsNull && probeEntities.Add(e.Key))
                    {
                        var at = e.MapPosition; var flat = e.IsFlat;
                        var c = e.Character;
                        if (c != null)
                        {
                            probeCharacters++; var n = c.Name;
                            if (c.Opacity < 0 || c.Opacity > 1) throw new InvalidOperationException("opacity " + c.Opacity);
                        }
                    }
                }
                var le = ev.Layer.Entity; if (!le.IsNull) { var p2 = le.MapPosition; }
                // Once a frame: how much two characters' drawable bodies overlap (0 or more; mostly 0).
                if (!probeOverlapDone && ev.Layer.Drawable && le.Character != null && ev.Layer.Id != "SHD")
                {
                    if (!probeLastBody.IsNull && probeLastBody.Owner != ev.Layer.Owner) { if (ev.Layer.SolidOverlap(probeLastBody) < 0) throw new InvalidOperationException("negative overlap"); probeOverlaps++; probeOverlapDone = true; }
                    probeLastBody = ev.Layer;
                }
                if (ev.Layer.Equals(ev.Layer) == false || ev.Layer != ev.Layer || ev.Layer.GetHashCode() != ev.Layer.GetHashCode()) throw new InvalidOperationException("equality");
            }
            catch (Exception ex) { ProbeError("layer", ex); }
        });
        // The interface drawn into an off-screen picture: WorksTest has no picture of its own, so From stays as it is.
        WorldDraw.InterfaceOffset.Add(this, e => { var from = e.From; });
        int floorSeen = 0, tileSeen = 0;
        WorldDraw.DrawLayer.Add(this, e =>
        {
            if (throwNext) { throwNext = false; Log.Info("drawthrow: throwing now"); throw new InvalidOperationException("WorksTest: a drawing handler failing on purpose"); }
            if (!probeOn || !e.Layer.IsFlat || !e.Layer.IsPlainSprite || (++floorSeen % 7) != 0) return false;
            e.Layer.DrawAsGame(e.Context, e.View);     // the game's own drawing, from a handler: the picture must stay the same
            probeReplaced++;
            return true;
        });
        WorldDraw.RouteTileExtras.Add(this, e =>
        {
            if (!probeOn) return;
            probeTiles++;
            if (e.Tile.IsNull || !e.Layer.IsNull) throw new InvalidOperationException("tile route: tile " + e.Tile.IsNull + ", layer " + e.Layer.IsNull);
            if (e.Current != null && e.Current.Below != null) probeBelow++;
            if ((++tileSeen % 5) != 0) return;
            e.AlsoInto(WorldDraw.Picture(this, "tiles"));
            probeTilesOwn++;
        });
        WorldDraw.ShaderPassStarting.Add(this, e =>
        {
            if (!probeOn) return;
            try
            {
                probePasses++;
                foreach (var kv in Outlines.All(e.View)) { probeOutlines++; if (kv.Value) probeHidden++; var o = kv.Key; if (!o.IsNull) { var ob = o.Bounds; if (!Outlines.IsHidden(o) != !kv.Value) throw new InvalidOperationException("IsHidden disagrees with All"); } }
                foreach (var kv in e.View.ShaderLayers) probeShaderLayers += kv.Value.Count;
            }
            catch (Exception ex) { ProbeError("shader pass", ex); }
        });
        WorldDraw.ShaderPassDone.Add(this, e =>
        {
            if (!probeOn) return;
            try { var d = e.Context.Device; if (d == null) throw new InvalidOperationException("no device"); var batch = e.Context.Batch; }
            catch (Exception ex) { ProbeError("shader pass done", ex); }
            // The batch handles as Wall Vision's fills use them after the pass, drawing nothing: the active batch ended,
            // the game's batch begun and ended plain and with the Outline shader's effect (its parameters set for a
            // shader layer), the world batch begun and ended, then the normal batch resumed as the pass leaves it.
            var g = e.Context.Device; var scissor = g.ScissorRectangle;
            var clip = scissor.X != 0 || scissor.Y != 0 ? e.View.Clip : null;
            e.Context.EndBatch();
            try
            {
                var game = e.Context.Batch;
                if (game.IsNull) throw new InvalidOperationException("no game batch");
                game.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null);
                game.End();
                var shader = LayerShader.Find("Outline");
                var effect = shader.Effect(e.Context, e.View);
                var some = e.View.ShaderLayers.SelectMany(kv => kv.Value).FirstOrDefault();
                if (effect != null && !some.IsNull) shader.SetParameters(effect, some, e.View);
                game.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, effect);
                game.End();
                e.View.BeginWorldBatch(e.Context, SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
                e.Context.EndBatch();
                probeBatchCycles++;
            }
            catch (Exception ex) { ProbeError("batches", ex); }
            finally { e.Context.ResumeBatch(clip); }
        });
        WorldDraw.WorldDone.Add(this, e =>
        {
            if (!probeOn) return;
            try
            {
                probeDone++;
                probeOverlapDone = false; probeLastBody = default(Layer);
                if (e.View.Key != null) probeViews++;
                var gameOff = Outlines.GameOff;
                probeZoom = e.View.Zoom;
                var clip = e.View.Clip;
                var shader = LayerShader.Find("Outline");
                if (shader.IsNull) throw new InvalidOperationException("no Outline shader");
                if (!LayerShader.Find("no such shader").IsNull) throw new InvalidOperationException("a shader that doesn't exist was found");
                if (Interface.PixelsPerUnit <= 0) throw new InvalidOperationException("scale " + Interface.PixelsPerUnit);
                if (Interface.CapturingSaveScreenshot(e.Context.Device)) Log.Info("drawprobe: capturing a save screenshot this frame");
            }
            catch (Exception ex) { ProbeError("world done", ex); }
            if (--probeLeft > 0) return;
            probeOn = false;
            Log.Info("drawprobe: frames " + probeDone + "/" + probeFrames + ", layers " + probeLayers + " (drawable " + probeDrawable + ", flat " + probeFlat + "), entities " + probeEntities.Count
                + ", characters " + probeCharacters + ", outlined sets " + probeOutlined + ", replaced " + probeReplaced + ", tiles " + probeTiles + " (own " + probeTilesOwn + ")"
                + ", shader passes " + probePasses + " (layers in it " + probeShaderPassLayers + ", batch cycles " + probeBatchCycles + "), owners outlined " + probeOwnersOutlined
                + ", overlaps " + probeOverlaps + ", below " + probeBelow + ", view keys " + probeViews + ", outlines " + probeOutlines + " (hidden " + probeHidden + "), shader layers " + probeShaderLayers + ", zoom " + probeZoom
                + ", scale " + Interface.PixelsPerUnit + ", kinds " + string.Join("/", probeKinds.OrderBy(k => k).ToArray()) + ", ids " + string.Join("/", probeIds.OrderBy(k => k).ToArray())
                + ", errors " + probeErrors + (probeFirstError == null ? "" : " (first: " + probeFirstError + ")"));
        });
    }
}
