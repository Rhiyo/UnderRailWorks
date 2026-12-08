// UnderRailWorks: music and sound effects. The game's side (measured from its code;
// research notes, not in the repo: music-console-feats-ai.md):
// - The audio manager (b6d, the dd7 service) builds a song table (id -> SongInfo za, whose SourcePath is relative to
//   the data folder, or absolute) and a sound table (id -> d6c, which loads its SoundEffect once) from the audio bank,
//   in its private c(). Songs are .ogg (decoded by Works' music player), sounds were the game's .xnb (Works puts a WAV's
//   SoundEffect in their place).
// - Which song plays: c4m.ai6() every frame picks the highest of three layers (menu; the map's; the current area's
//   "Music" property) and asks dd7.ad3(id, volume, start, end) when it changes. The game has no combat music.
// - Every sound plays by id: dd7.aeb(id, volume, loop, category).
// Nothing here is saved (the game's MusicOverride_ world variables are left alone).
//   Music.Replace(this, "Junkyard", "music/junkyard.ogg");   var fight = Music.Add(this, "fight", "music/fight.ogg");
//   Music.Choosing.Add(this, c => { if (Combat.InCombat) c.Song = fight; });     // "mymod/fight"
//   Sound.Replace(this, "Interface.ButtonClick", "sounds/click.wav");   Sound.Play("Interface.ButtonClick");
//   var zap = Sound.Add(this, "zap", "sounds/zap.wav");   Sound.Play(zap);     // "mymod/zap"
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // The game's music: its songs, mods' new or replaced songs, and choosing what plays.
    public static class Music
    {
        // The game's song ids (from its audio bank; mods' added ones too once applied); empty before the bank is built.
        public static IList<string> Songs { get { var b = AudioHooks.Bank; return b == null ? new List<string>() : AudioHooks.SongTable(b).Keys.OrderBy(k => k).ToList(); } }
        // The song id chosen to play now (the game's, or a Music.Choosing handler's); null before the first choice or
        // when nothing is chosen.
        public static string Current { get { return AudioHooks.Playing; } }

        // The song id plays the mod's .ogg instead (every place the game plays it). Two mods replacing or adding one id:
        // the one later in the load order is used, the clash logged, the other's back when that mod goes. Throws
        // ArgumentException for no file or one outside the mod's folder; a missing file is logged.
        public static void Replace(WorksMod mod, string id, string oggFile) { ModScope.Leaves(mod.Id, "music"); AudioHooks.Songs.Set(mod.Id, id.ToLowerInvariant(), new KeyValuePair<string, bool>(ModFiles.Resolve(mod, oggFile, "song " + id), false)); AudioHooks.Reapply(); }
        // A new song of the mod's: id is the mod's own (letters, digits, '_', '-'). Returns its song id,
        // "<mod id>/<id>" lower-cased ("mymod/fight"), to play from Music.Choosing; it never replaces a game song or
        // another mod's (Music.Replace does that). Where the game's data names a song (an area's "Music" property, a
        // campaign's map through the data overlay), the plain id finds it too while it isn't one of the game's song
        // ids (two mods with that id: the later in the load order; logged). Throws ArgumentNullException without a
        // mod, ArgumentException for an id that isn't one, no file or one outside the mod's folder; a missing file is
        // logged.
        public static string Add(WorksMod mod, string id, string oggFile)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            ModIds.CheckContentId("song", id);
            var full = (ModIds.Lower(mod.Id) + "/" + id).ToLowerInvariant();
            ModScope.Leaves(mod.Id, "music");
            AudioHooks.Songs.Set(mod.Id, full, new KeyValuePair<string, bool>(ModFiles.Resolve(mod, oggFile, "song " + id), true));
            AudioHooks.ShortSongs.Set(mod.Id, id.ToLowerInvariant(), full);
            AudioHooks.Reapply();
            return full;
        }

        // Every frame, the song to play is chosen: SongChoice.GameChoice is what the game plays (or would), Song what
        // plays (null: the game's choice); set Song to a song id (the game's or Music.Add's) to play that instead, or
        // back to null. Handlers run in load order, each seeing the Song the one before set: the last mod has the final
        // say.
        public static readonly Hook<Action<SongChoice>> Choosing = new Hook<Action<SongChoice>>("Music.Choosing");
    }

    // Arguments of Music.Choosing: the game's song and the one to play.
    public sealed class SongChoice
    { internal SongChoice() { }
        // The song id the game plays or chose (null: none, e.g. silence between songs).
        public string GameChoice { get; internal set; }
        // The song id to play instead (a game song or one from Music.Add); null: the game's choice.
        public string Song { get; set; }
    }

    // The game's sound effects by id: playing them, and mods' new, replaced or remapped sounds.
    public static class Sound
    {
        // Every sound id the game has (e.g. "Interface.ButtonClick").
        public static IList<string> Ids { get { var b = AudioHooks.Bank; return b == null ? new List<string>() : AudioHooks.SoundTable(b).Keys.OrderBy(k => k).ToList(); } }
        // The sound id plays the mod's WAV (16-bit PCM) instead. Two mods using one id: the one later in the load order
        // is used, the clash logged, the other's back when that mod goes. Throws ArgumentException for no file or one
        // outside the mod's folder; a missing file is logged.
        public static void Replace(WorksMod mod, string id, string wavFile) { ModScope.Leaves(mod.Id, "sounds"); AudioHooks.Sounds.Set(mod.Id, id, ModFiles.Resolve(mod, wavFile, "sound " + id)); AudioHooks.Reapply(); }
        // A new sound of the mod's: id is the mod's own (letters, digits, '_', '-'). Returns its sound id,
        // "<mod id>/<id>" with the mod id lower-cased ("mymod/zap"), for Sound.Play, Sound.Start and Sound.Remap; it never
        // replaces a game sound or another mod's (Sound.Replace does that). Where the game's data names a sound (a
        // campaign's data through the data overlay), the plain id finds it too while it isn't one of the game's sound
        // ids (two mods with that id: the later in the load order; logged). Throws ArgumentNullException without a
        // mod, ArgumentException for an id that isn't one, no file or one outside the mod's folder; a missing file is
        // logged.
        public static string Add(WorksMod mod, string id, string wavFile)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            ModIds.CheckContentId("sound", id);
            var full = ModIds.Lower(mod.Id) + "/" + id;
            ModScope.Leaves(mod.Id, "sounds");
            AudioHooks.Sounds.Set(mod.Id, full, ModFiles.Resolve(mod, wavFile, "sound " + id));
            AudioHooks.ShortSounds.Set(mod.Id, id, full);
            AudioHooks.Reapply();
            return full;
        }
        // Plays a sound by id at volume 0..1 (as an interface sound, once); nothing before the game's audio is up.
        // Intent-level: built on Sound.Start (SoundKind.Interface, not looped), the handle dropped.
        public static void Play(string id, float volume = 1f) { Start(ModScope.Current, id, volume, false, SoundKind.Interface); }
        // Low-level: plays a sound by id and returns its handle (pause, resume, change its volume, stop it). volume
        // 0..1 is the sound's own; the game multiplies it by kind's slider, the master volume and the sound's own
        // volume in the audio bank. loop: plays until stopped. Null when the id is unknown (the game logs it), the id
        // is empty, or the game's audio isn't up. The mod's sounds still playing are stopped when it is reloaded or
        // switched off.
        public static SoundHandle Start(WorksMod mod, string id, float volume = 1f, bool loop = false, SoundKind kind = SoundKind.Effects)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            return Start(mod.Id, id, volume, loop, kind);
        }
        internal static SoundHandle Start(string owner, string id, float volume, bool loop, SoundKind kind)
        {
            var a = bpo.GetService<dd7>();
            if (a == null || string.IsNullOrEmpty(id)) return null;
            var guid = a.aeb(id, volume, loop, (c9z)(int)kind);
            if (!guid.HasValue) return null;
            var h = new SoundHandle(guid.Value, id, kind, volume, owner);
            lock (started) { started.RemoveAll(x => !x.Active); if (owner != null) started.Add(h); }
            return h;
        }
        static readonly List<SoundHandle> started = new List<SoundHandle>();
        // Wherever the game plays oldId, newId plays instead. Two mods remapping one id: the one later in the load order
        // is used (the clash logged). Gone when the mod is reloaded or switched off.
        public static void Remap(WorksMod mod, string oldId, string newId) { AudioHooks.Remaps.Set(mod.Id, oldId, newId); }
        internal static void Forget(string mod)
        {
            List<SoundHandle> mine;
            lock (started) { mine = started.Where(h => string.Equals(h.Owner, mod, StringComparison.OrdinalIgnoreCase)).ToList(); started.RemoveAll(mine.Contains); }
            int stopped = mine.Count(h => h.Stop());
            if (stopped > 0) Log.Write("sound: " + mod + ": " + stopped + " sound(s) still playing stopped");
            AudioHooks.Remaps.Forget(mod);
            // Its songs and sounds: another mod's for the same id comes back (two mods using one id: the later in the
            // load order wins, OwnedStack); the game's own only after a restart (ModScope.Leaves).
            AudioHooks.ShortSongs.Forget(mod); AudioHooks.ShortSounds.Forget(mod);
            if (AudioHooks.Songs.Forget(mod).Concat(AudioHooks.Sounds.Forget(mod).Select(c => (object)c)).Any()) AudioHooks.Reapply();
        }
    }
}

namespace UnderRailWorks
{
    // Which of the game's volume sliders a sound follows (the game's categories; Options -> Sound). Each is
    // multiplied by the master volume.
    public enum SoundKind
    {
        // The Effects slider (most of the game's sounds: weapons, footsteps, abilities).
        Effects = 0,
        // The Ambient slider (area loops, e.g. the void torch's hum).
        Ambient = 1,
        // The Music slider (the game plays its songs through its own player, not as sounds).
        Music = 2,
        // No slider of its own: the master volume only (the game plays no sound in it).
        Other = 3,
        // The Interface slider (button clicks, the game's interface sounds; Sound.Play uses it).
        Interface = 4,
    }

    // A sound started with Sound.Start: pause, resume, change its volume or stop it. Every member does nothing (or
    // answers false / null) once the sound has stopped or finished; the game forgets finished sounds a few frames later.
    public sealed class SoundHandle
    {
        readonly Guid guid;
        internal readonly string Owner;
        float volume;
        internal SoundHandle(Guid guid, string id, SoundKind kind, float volume, string owner) { this.guid = guid; Id = id; Kind = kind; this.volume = volume; Owner = owner; }
        static dd7 Audio { get { return bpo.GetService<dd7>(); } }
        // The sound id it plays.
        public string Id { get; private set; }
        // The slider it follows.
        public SoundKind Kind { get; private set; }
        // The game's state of the sound: Playing, Paused or Stopped; null once the game has forgotten it
        // (stopped with Stop, or finished and cleared) or without the game's audio.
        public SoundState? State { get { var a = Audio; return a == null ? null : a.aec(guid); } }
        // Playing now (not paused, not finished).
        public bool IsPlaying { get { return State == SoundState.Playing; } }
        // Paused with Pause.
        public bool IsPaused { get { return State == SoundState.Paused; } }
        // Playing or paused: not stopped, not finished.
        public bool Active { get { var s = State; return s == SoundState.Playing || s == SoundState.Paused; } }
        // Stops it for good; false when it had already stopped or finished (not Active: the game keeps a
        // finished sound in its table for a few frames, and stopping it there would still answer true).
        public bool Stop() { var a = Audio; return a != null && Active && a.ad7(guid, false); }
        // Pauses it; false when it has stopped or finished.
        public bool Pause() { var a = Audio; return a != null && Active && a.ad8(guid); }
        // Resumes it after Pause; false when it isn't paused.
        public bool Resume() { var a = Audio; return a != null && a.ad9(guid); }
        // Its own volume, 0..1 (as given to Sound.Start; the sliders and master volume multiply it). Setting it changes
        // the playing sound; a stopped one keeps the value and plays nothing.
        public float Volume
        {
            get { return volume; }
            set { volume = MathHelper.Clamp(value, 0f, 1f); var a = Audio; if (a != null) a.aea(guid, volume); }
        }
        // The volume it plays at now, with the slider, the master volume and the bank's volume applied (the game's
        // SoundEffectInstance.Volume); 0 once forgotten.
        public float Heard { get { var a = Audio; return a == null ? 0f : a.aed(guid); } }
    }
}

namespace UnderRailWorks.Internal
{
    static class AudioHooks
    {
        // Song id -> (file, new); sound id -> file; Sound.Remap's old id -> the new one. Each mod's entry kept; the one in
        // effect is the mod's lowest in the load order (clashes logged); a mod's go when it is reloaded or switched off.
        internal static readonly OwnedStack<KeyValuePair<string, bool>> Songs = Stacks.Make<KeyValuePair<string, bool>>("song");
        internal static readonly OwnedStack<string> Sounds = Stacks.Make<string>("sound");
        internal static readonly OwnedStack<string> Remaps = Stacks.Make<string>("sound remap");
        // Mods' added songs and sounds by their plain ids (what the game's data may write) -> their full ids.
        internal static readonly OwnedStack<string> ShortSongs = Stacks.Make<string>("song short id");
        internal static readonly OwnedStack<string> ShortSounds = Stacks.Make<string>("sound short id");
        internal static b6d Bank;
        internal static string Playing;

        const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly FieldInfo SongsField = typeof(b6d).GetField("m_e", Priv) ?? typeof(b6d).GetField("e", Priv);
        static readonly FieldInfo SongListField = typeof(b6d).GetField("m_f", Priv) ?? typeof(b6d).GetField("f", Priv);
        static readonly FieldInfo SoundsField = typeof(b6d).GetField("g", Priv);
        static readonly FieldInfo EffectField = typeof(d6c).GetField("m_b", Priv) ?? typeof(d6c).GetField("b", Priv);
        static readonly FieldInfo CurrentChoice = typeof(c4m).GetField("a", Priv);
        internal static Dictionary<string, abr> SongTable(b6d b) { return (Dictionary<string, abr>)SongsField.GetValue(b); }
        internal static Dictionary<string, d6c> SoundTable(b6d b) { return (Dictionary<string, d6c>)SoundsField.GetValue(b); }

        internal static void Reapply() { if (Bank != null) try { Apply(Bank); } catch (Exception ex) { Log.Warn("audio: " + ex.Message); } }

        static void Built(b6d __instance) { try { Bank = __instance; Reapply(); } catch (Exception ex_) { PatchGuard.Failed("Audio.Built", ex_); }
    }

        static void Apply(b6d b)
        {
            var songs = SongTable(b); var list = (List<abr>)SongListField.GetValue(b);
            foreach (var id in Songs.Keys)
            {
                KeyValuePair<string, bool> file;
                if (!Songs.TryGet(id, out file)) continue;
                var kv = new KeyValuePair<string, KeyValuePair<string, bool>>(id, file);
                abr song;
                if (songs.TryGetValue(kv.Key, out song)) song.d().d(kv.Value.Key);     // za.SourcePath: an absolute path is used as is
                else if (kv.Value.Value)
                {
                    var info = new za();
                    info.b(kv.Key); info.c(kv.Key); info.d(kv.Value.Key); info.a(1f);
                    info.a(b1g.b); info.a(bbs.b);     // fade in, fade out
                    song = new abr(info);
                    songs[kv.Key] = song; list.Add(song);
                }
                else { Log.Write("audio: no song " + kv.Key + " to replace"); continue; }
            }
            var sounds = SoundTable(b);
            foreach (var id in Sounds.Keys)
            {
                string file;
                if (!Sounds.TryGet(id, out file)) continue;
                var kv = new KeyValuePair<string, string>(id, file);
                var effect = AssetStore.LoadSound(kv.Value);
                if (effect == null) continue;
                d6c entry;
                if (!sounds.TryGetValue(kv.Key, out entry))
                {
                    var info = new dv5(); info.b(kv.Key); info.c(kv.Key); info.d(kv.Value);
                    sounds[kv.Key] = entry = new d6c(info);
                }
                EffectField.SetValue(entry, effect);     // d6c only loads its sound when it has none
            }
            Log.Write("audio: " + Songs.Count + " songs and " + Sounds.Count + " sounds from mods");
        }

        // c4m.ai6(): the per-frame song choice.
        static bool chooseFailed;
        static string gameChoice;     // the game's last own choice (while a mod's song plays, the game's is replaced)
        static bool Choose(c4m __instance)
        {
            if (chooseFailed) return true;
            try { return ChooseSong(__instance); }
            catch (Exception ex) { chooseFailed = true; Log.Write("audio: song choice failed, the game chooses from now on: " + ex); return true; }
        }

        static bool ChooseSong(c4m __instance)
        {
            string want = null;
            var current = CurrentChoice.GetValue(__instance) as bn3;
            if (Music.Choosing.Any)
            {
                var id = current == null ? null : current.a();
                var c = new SongChoice { GameChoice = id != null && id.StartsWith("works:", StringComparison.Ordinal) ? gameChoice : id };
                Music.Choosing.Run(h => h(c));
                want = string.IsNullOrEmpty(c.Song) ? null : c.Song;
            }
            if (want == null)
            {
                // Ours (marked "works:"; Ordinal: a culture comparison ignores control characters, which matched every id):
                // let the game choose again.
                if (current != null && current.a() != null && current.a().StartsWith("works:", StringComparison.Ordinal)) CurrentChoice.SetValue(__instance, null);
                Playing = current == null ? null : current.a();
                gameChoice = Playing;
                return true;
            }
            if (current == null || !string.Equals(current.a(), "works:" + want, StringComparison.Ordinal))
            {
                var a = bpo.GetService<dd7>();
                if (a != null) a.ad3(want.ToLowerInvariant(), 1f, b1g.b, current == null ? (bbs?)null : bbs.b);
                CurrentChoice.SetValue(__instance, new bn3("works:" + want));
            }
            Playing = want;
            return false;
        }

        // dd7.aeb(id, ...): a sound played by id. Sound.Remap's remaps, then a plain id that isn't one of the game's
        // sounds but is a mod sound's own id becomes its full id (Sound.Add). Pass-through while no mod remaps or adds.
        static void Remap(b6d __instance, ref string __0)
        { try {
            if (__0 == null) return;
            string to;
            if (Remaps.Count > 0 && Remaps.TryGet(__0, out to)) __0 = to;
            if (ShortSounds.Count > 0 && __0.IndexOf('/') < 0 && !SoundTable(__instance).ContainsKey(__0) && ShortSounds.TryGet(__0, out to)) __0 = to;
        } catch (Exception ex_) { PatchGuard.Failed("Audio.Remap", ex_); }
        }

        // dd7.ad3(id, ...): the song to play (the game's per-frame choice, c4m, with an area's "Music" property; Works'
        // Music.Choosing). A plain id that isn't one of the game's songs but is a mod song's own id becomes its full id
        // (Music.Add). Pass-through while no mod adds a song.
        static void SongById(b6d __instance, ref string __0)
        { try {
            string to;
            if (ShortSongs.Count == 0 || __0 == null || __0.IndexOf('/') >= 0 || SongTable(__instance).ContainsKey(__0.ToLowerInvariant())) return;
            if (ShortSongs.TryGet(__0.ToLowerInvariant(), out to)) __0 = to;
        } catch (Exception ex_) { PatchGuard.Failed("Audio.SongById", ex_); }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(AudioHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(typeof(b6d).GetMethod("c", Priv, null, Type.EmptyTypes, null), postfix: m("Built"));
            harmony.Patch(typeof(c4m).GetMethod("ai6", BindingFlags.Instance | BindingFlags.Public), prefix: m("Choose"));
            harmony.Patch(typeof(b6d).GetMethod("aeb"), prefix: m("Remap"));
            harmony.Patch(typeof(b6d).GetMethod("ad3"), prefix: m("SongById"));
            var a = bpo.GetService<dd7>() as b6d;     // already built (Works installs after the game started)
            if (a != null) Built(a);
        }
    }
}
