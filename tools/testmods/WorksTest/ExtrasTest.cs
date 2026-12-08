// WorksTest: sound handles, the tile-extras hook, per-object light and content-pack extension (Nov 30 2026, group D1;
// tools/smoketest/extras.sh runs them):
//   wt.d1sound [id]: Sound.Start (looped, Ambient) with its handle paused, resumed, its volume changed and stopped, each
//     step logged with the game's SoundState; then the same sound started once per SoundKind, its heard volume logged;
//     one more looped sound is left playing (Works must stop it when WorksTest is reloaded or switched off: "sound: ... stopped").
//   wt.d1decal [on|off]: a WorldDraw.TileExtrasDrawn handler draws a magenta decal (TileMarks.Draw) under every other
//     character within 12 tiles; after 120 frames "d1: decals ..." with how many were drawn.
//   wt.d1glow [on|off]: Lights.Modify lights the nearest other character fully, tinted green; logs the light it
//     had and how many objects the hook saw in a frame.
//   wt.d1pack: ContentPack.ParseCondition / ParseEffects from code (a good one tested and run, a bad one's message),
//     and what the pack section "WorksTest.notes" and the trigger event "WorksTest.ping" (content/extras.json) loaded.
//   wt.d1ping <name>: fires the pack triggers using "WorksTest.ping" whose "name" matches.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using UnderRailWorks;

public sealed partial class WorksTest
{
    readonly HashSet<Point> d1Decals = new HashSet<Point>();
    int d1DecalFrames, d1DecalsDrawn, d1DecalTiles; bool d1DecalOn;
    Character d1Glow; int d1GlowSeen, d1GlowObjects, d1GlowFrames; Color? d1GlowWas;
    readonly List<string> d1Notes = new List<string>();
    readonly List<PackTrigger> d1Pings = new List<PackTrigger>();

    void ExtrasTest()
    {
        Commands.Add(this, "wt.d1sound", "wt.d1sound [id]: Sound.Start's handle paused, resumed, its volume changed and stopped; the heard volume per SoundKind", a =>
        {
            var ids = Sound.Ids;
            var id = a.Length > 0 ? a[0] : ids.FirstOrDefault(i => i.IndexOf("ambient", StringComparison.OrdinalIgnoreCase) >= 0) ?? ids.FirstOrDefault();
            var h = Sound.Start(this, id, 0.8f, true, SoundKind.Ambient);
            if (h == null) { Log.Info("d1: sound " + id + ": no handle"); return "no handle"; }
            Func<string> st = () => h.State + " playing " + h.IsPlaying + " paused " + h.IsPaused + " active " + h.Active;
            Log.Info("d1: sound " + id + " started (" + h.Kind + ", looped): " + st() + ", volume " + h.Volume.ToString("0.##") + ", heard " + h.Heard.ToString("0.###"));
            Log.Info("d1: sound pause " + h.Pause() + ": " + st());
            Log.Info("d1: sound resume " + h.Resume() + ": " + st());
            h.Volume = 0.25f;
            Log.Info("d1: sound volume 0.25: volume " + h.Volume.ToString("0.##") + ", heard " + h.Heard.ToString("0.###") + ", " + st());
            Log.Info("d1: sound stop " + h.Stop() + ": " + st() + "; again " + h.Stop() + ", resume " + h.Resume() + ", pause " + h.Pause());
            var heard = new List<string>();
            foreach (SoundKind k in Enum.GetValues(typeof(SoundKind)))
            {
                var s = Sound.Start(this, id, 1f, false, k);
                heard.Add(k + " " + (s == null ? "-" : s.Heard.ToString("0.###")));
                if (s != null) s.Stop();
            }
            Log.Info("d1: sound heard at volume 1 by kind: " + string.Join(", ", heard));
            var left = Sound.Start(this, id, 0.5f, true, SoundKind.Effects);
            Log.Info("d1: sound left playing: " + (left == null ? "none" : left.State.ToString()) + "; unknown id: " + (Sound.Start(this, "wt.noSuchSound") == null ? "null" : "a handle"));
            return "sound " + id;
        });

        WorldDraw.TileExtrasDrawn.Add(this, e =>
        {
            if (!d1DecalOn || !d1Decals.Contains(e.Tile.Location)) return;
            TileMarks.Draw(e.View, e.Context, e.Tile.Location, new Color(255, 0, 255) * 0.85f, TileMarkStyle.Fill);
            d1DecalsDrawn++;
        });
        WorldDraw.WorldDone.Add(this, e =>
        {
            if (d1DecalOn && d1DecalFrames > 0 && --d1DecalFrames == 0) Log.Info("d1: decals on " + d1DecalTiles + " tiles: drawn " + d1DecalsDrawn + " times in 120 frames");
            if (d1Glow != null && d1GlowFrames > 0 && --d1GlowFrames == 0)
                Log.Info("d1: glow on " + d1Glow.Name + ": its light was " + d1GlowWas + ", seen " + d1GlowSeen + " times in 60 frames; objects lit per frame " + d1GlowObjects / 60);
        });
        Commands.Add(this, "wt.d1decal", "wt.d1decal [on|off]: a decal (TileMarks.Draw in TileExtrasDrawn) under each other character within 12 tiles", a =>
        {
            d1DecalOn = a.Length == 0 || a[0] != "off";
            d1Decals.Clear();
            if (d1DecalOn && World.Player != null)
                foreach (var c in World.CharactersNear(World.Player.Position, 12f).Where(c => !c.IsPlayer))
                    d1Decals.Add(new Point((int)Math.Floor(c.Position.X), (int)Math.Floor(c.Position.Y)));
            d1DecalTiles = d1Decals.Count; d1DecalsDrawn = 0; d1DecalFrames = 120;
            Commands.CloseConsole();
            return "decals " + (d1DecalOn ? "on " + d1DecalTiles + " tiles" : "off");
        });

        Lights.Modify.Add(this, l =>
        {
            if (d1Glow == null) return;
            d1GlowObjects++;
            if (l.Object.Character != d1Glow) return;
            d1GlowSeen++;
            if (d1GlowWas == null) d1GlowWas = l.Color;
            l.Color = new Color(150, 255, 150);
        });
        Commands.Add(this, "wt.d1glow", "wt.d1glow [on|off]: Lights.Modify lights the nearest other character fully, tinted green", a =>
        {
            d1Glow = null; d1GlowWas = null; d1GlowSeen = d1GlowObjects = 0;
            if (a.Length > 0 && a[0] == "off") { Commands.CloseConsole(); return "glow off"; }
            var p = World.Player;
            d1Glow = p == null ? null : World.CharactersNear(p.Position, 12f).FirstOrDefault(c => !c.IsPlayer);
            d1GlowFrames = 60;
            Commands.CloseConsole();
            return d1Glow == null ? "nobody near" : "glow on " + d1Glow.Name + " at " + d1Glow.Position;
        });

        ContentPack.AddSection(this, "WorksTest.notes", s => s.Each("note", n =>
        {
            var when = n.Has("if") ? ContentPack.ParseCondition(n.Raw("if"), s.Where + ", note " + n.Text("text")) : null;
            d1Notes.Add(n.Text("text") + (when == null ? "" : " (if: " + when.Holds() + ")"));
        }));
        ContentPack.AddTrigger(this, "WorksTest.ping", t => d1Pings.Add(t));
        Commands.Add(this, "wt.d1ping", "wt.d1ping <name>: fires the content-pack triggers on \"WorksTest.ping\" whose name matches", a =>
        {
            var name = a.Length > 0 ? a[0] : "";
            int fired = 0;
            foreach (var t in d1Pings) if (t.Matches("name", name)) { t.Fire(); fired++; }
            Log.Info("d1: ping " + name + ": fired " + fired + " of " + d1Pings.Count + " triggers");
            return "fired " + fired;
        });
        Commands.Add(this, "wt.d1pack", "wt.d1pack: ContentPack.ParseCondition / ParseEffects from code, and the custom section's notes", a =>
        {
            var cond = ContentPack.ParseCondition("{ \"all\": [ { \"WorksTest.always\": true }, { \"not\": { \"flag\": \"wt_d1_never\" } } ] }", "WorksTest code");
            var effects = ContentPack.ParseEffects(new List<object> { new Dictionary<string, object> { { "WorksTest.log", "d1: parsed effect ran" } }, new Dictionary<string, object> { { "setFlag", "wt_d1_set" } } }, "WorksTest code");
            foreach (var e in effects) e.Apply();
            string bad;
            try { ContentPack.ParseCondition("{ \"money\": \"lots\" }", "WorksTest code, bad one"); bad = "no error"; }
            catch (FormatException ex) { bad = ex.Message; }
            Log.Info("d1: parsed condition " + cond.Holds() + ", effects " + effects.Length + " (flag set " + Variables.Global.Get("workstest.wt_d1_set", false) + "); bad: " + bad);
            Log.Info("d1: section wtNotes: " + string.Join("; ", d1Notes) + "; triggers on wtPing: " + d1Pings.Count);
            return "parsed";
        });
    }
}
