// UnderRailWorks: the game session for mods: starting a new game (the menu's New Game, the Rules screen alone,
// character creation alone, a game started as a .char's character), quitting to the main menu, the game over, and
// which character is this machine's player.
// The game's side: New Game is the menu's controller azl.aty() (workflow StartNewGame: d6f.arf makes the game, hj the
// Rules screen, h1 character creation, then StartGameInLocale); the Rules screen closes through hj.a(object, el5);
// QuitGameFromLocale is the in-game menu's Main Menu; the game over is dka.y() (its death screen). The player's sheet is
// cyt.v() (an au2).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ouroboros.Common;
using Ouroboros.Common.Data;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // The game session: starting a new game (Session.StartNewGame, StartNewGameAs, ChooseNewGameRules,
    // OpenCharacterCreation, CreationImport), whether a .char fits a game (CharacterFileProblems), this game's XP system
    // (ExperienceSystemName), quitting to the main menu (QuitToMainMenu), the game over (EndGame), and which character
    // is this machine's player (MakePlayer). The world itself (the player, zones, spawning) is World's.
    public static class Session
    {
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // This machine's player becomes c (its HUD, inventory and character windows, quick bar, camera, fog of war); the
        // old player's body stays as a character with its own sheet. For a game shown from elsewhere (e.g. a co-op
        // mod's copy): saving it here afterwards would save c as the player. True at once if c already is; false: no game, or c has no player
        // sheet (Character.HasPlayerSheet).
        public static bool MakePlayer(Character c)
        {
            var game = bpo.GetService<cnk>();
            var state = game == null ? null : game.aqu();
            var newBody = c == null ? null : c.Entity as c5x;
            var newAspect = newBody == null ? null : newBody.GetAspect<amc>();
            var newSheet = newAspect == null ? null : newAspect.aa() as au2;
            if (state == null || newSheet == null || World.SheetProvider == null) return false;
            var oldSheet = state.v();
            if (oldSheet == newSheet) return true;
            // The HUD's quick-bar slots (dvx) subscribe to the player's sheet and never let go: unbound first (as the
            // game's export does, ps.amy), or the old sheet keeps handlers that can't be saved (a zone stored with that
            // character fails: "Zone transition failed").
            var hud = bpo.GetService<ps>();
            if (hud != null && Hud.Exists) hud.amy();
            var oldBody = oldSheet == null ? null : oldSheet.b() as c5x;
            var oldAspect = oldBody == null ? null : oldBody.GetAspect<amc>();
            if (oldAspect != null)
            {
                World.SheetProvider.SetValue(oldAspect, new StandAloneProvider<efk>(oldSheet));
                oldAspect.h(false);
                World.SetPlayerFlag(oldBody, false);
            }
            state.a(newSheet);
            newSheet.a((b0b)newBody);
            World.SheetProvider.SetValue(newAspect, new dsx());
            newAspect.h(true);
            World.SetPlayerFlag(newBody, true);
            var screens = bpo.GetService<ps>();
            if (screens != null && Hud.Exists) { screens.anc(); Camera.FitSoon(); }      // the HUD binds the sheet when it's built
            Log.Write("world: the player is now " + c.Name);
            return true;
        }

        // On the main menu: the game's New Game (its rules screen, then character creation, then the first zone), as the
        // menu's button. False: not on the main menu.
        public static bool StartNewGame()
        {
            var menu = UiPopups.Screen() as a8k;
            var controller = menu == null ? null : typeof(a8k).GetFields(Inst | BindingFlags.DeclaredOnly).Where(f => f.FieldType == typeof(azl)).Select(f => f.GetValue(menu) as azl).FirstOrDefault(c => c != null);
            if (controller == null) return false;
            controller.aty();
            return true;
        }

        // On the main menu: the game's character creation alone, for a character made for elsewhere (e.g. a co-op mod's
        // character for another player's game). The new game is made behind it as New Game makes it, then StartCharacterGeneration
        // runs; the Rules screen (difficulty, XP system: the game's, not the character's) is skipped. Its Cancel says
        // backText (default "Back") and goes straight back to the main menu (no "are you sure": nothing is lost,
        // there's no game). Pair it with CharacterCreation.Accepting (NewCharacter.Cancel()), else Accept starts that
        // new game. False: not on the main menu.
        public static bool OpenCharacterCreation() { return OpenCharacterCreation("Back"); }
        // The same, with its Cancel button saying backText (null or empty: the game's own text).
        public static bool OpenCharacterCreation(string backText)
        {
            CreationBackText = string.IsNullOrEmpty(backText) ? null : backText;
            if (!(UiPopups.Screen() is a8k)) return false;
            CreationOnly = true;     // the new game behind it isn't a game (yet): mods' NewGame / GameStarted wait (Saves.CreationClosing)
            bpo.GetServiceOrThrow<cnk>().arf();
            kl.a();
            bpo.GetServiceOrThrow<d4m>().avp(dla.a(TimelapseVertigo.Common.TimelapseWorkflows.StartCharacterGeneration));
            Log.Write("world: character creation (no rules screen)");
            return true;
        }

        internal static bool CreationOnly;
        internal static string CreationBackText;
        internal static Action<NewGameRules> RulesChosen;
        // The Rules screen's Accept went to ChooseNewGameRules' callback (set in RulesClosing, read once by
        // NewGameOptions.Accepted, which runs right after it in the same Accept).
        internal static bool RulesTaken;
        static readonly FieldInfo CustomRules = typeof(cyt).GetField("r", BindingFlags.Instance | BindingFlags.Public);     // cyt.r: custom difficulty settings (also a method name)     // ChooseNewGameRules: waiting for its Rules screen

        // On the main menu: the game's own Rules screen for a new game (difficulty, XP system, custom rules, the Mods tab)
        // alone, with Back instead of Close. Accept: done gets the rules chosen (to start a game with them later:
        // StartNewGameAs(file, rules)); Back: done gets null. Either way the main menu comes back. False: not on the main
        // menu, or done is null.
        public static bool ChooseNewGameRules(Action<NewGameRules> done) { return ChooseNewGameRules(done, null); }
        // previous: the screen opens with those rules chosen (difficulty, XP system, custom settings, the Mods tab).
        public static bool ChooseNewGameRules(Action<NewGameRules> done, NewGameRules previous)
        {
            if (done == null || !(UiPopups.Screen() is a8k)) return false;
            CreationOnly = true;     // the game made behind the screen isn't one: mods' NewGame / GameStarted wait
            RulesChosen = done;
            bpo.GetServiceOrThrow<cnk>().arf();
            kl.a();
            new hj().a();
            var screen = UiPopups.Screen() as c9v;
            if (screen != null)
            {
                var close = dh9.c("Close"); var cancel = dh9.c("Cancel");
                foreach (var f in typeof(c9v).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Where(f => f.FieldType == typeof(dak)))
                {
                    var b = f.GetValue(screen) as dak;
                    if (b != null && (b.Text == close || b.Text == cancel)) b.Text = "Back";
                }
                if (previous != null) try { ShowRules(screen, previous); } catch (Exception ex) { Log.Warn("world: rules shown again: " + ex.Message); }
            }
            Log.Write("world: the Rules screen (for a game started later)");
            return true;
        }

        // The Rules screen showing rules chosen before: its difficulty and XP icons ticked (as its own click handlers do,
        // c9v.c / a), the Custom tab enabled for a custom difficulty, its sliders set (c9v.a(GameDifficultySettings)),
        // the Mods tab's values.
        static void ShowRules(c9v screen, NewGameRules r)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            foreach (var f in typeof(c9v).GetFields(any).Where(f => f.FieldType == typeof(List<bw9>)))
            {
                var items = f.GetValue(screen) as List<bw9>;
                if (items == null) continue;
                foreach (var i in items)
                {
                    if (i.Tag is TimelapseVertigo.Rules.GameDifficulty) i.Checked = (TimelapseVertigo.Rules.GameDifficulty)i.Tag == r.D;
                    else if (i.Tag is TimelapseVertigo.Rules.Characters.ExperienceSystem) i.Checked = (TimelapseVertigo.Rules.Characters.ExperienceSystem)i.Tag == r.X;
                }
            }
            var customTab = typeof(c9v).GetField("d", any);
            var tab = customTab == null ? null : customTab.GetValue(screen) as euz;
            if (tab != null) tab.Enabled = r.D == TimelapseVertigo.Rules.GameDifficulty.Custom;
            if (r.Custom != null)
            {
                var set = typeof(c9v).GetMethods(any).FirstOrDefault(m => m.Name == "a" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == r.Custom.GetType());
                if (set != null) set.Invoke(screen, new[] { r.Custom });
            }
            NewGameOptions.Show(r.Mods);
            Log.Write("world: the Rules screen shows " + r.Difficulty + ", " + r.Experience + " experience");
        }

        // hj's close handler: with ChooseNewGameRules, the rules are kept and the main menu comes back.
        internal static bool RulesClosing(el5 result)
        {
            var done = RulesChosen;
            if (done == null) return true;
            RulesChosen = null; CreationOnly = false;
            NewGameRules rules = null;
            if (result != null && result.a() == cku.a)
            {
                RulesTaken = true;     // the Accept's own postfix (NewGameOptions.Accepted) runs after this: no game to put them in
                var game = bpo.GetServiceOrThrow<cnk>().aqu();
                rules = new NewGameRules { D = game.i(), X = game.v().e(), Custom = CustomRules.GetValue(game), Mods = NewGameOptions.Values() };
                Log.Write("world: rules chosen: " + rules.Difficulty + ", " + rules.Experience + " experience");
            }
            bpo.GetServiceOrThrow<d4m>().avp(dla.a(TimelapseVertigo.Common.TimelapseWorkflows.ReturnToMainMenu));
            try { done(rules); } catch (Exception ex) { Log.Warn("world: rules chosen: a handler failed: " + ex); }
            return false;
        }

        // A new game with these rules (no Rules screen) and the character in the .char (no creation). rules null: as
        // StartNewGameAs(characterFile), with the Rules screen. False: not on the main menu, no such file, or it has no
        // player sheet.
        public static bool StartNewGameAs(string characterFile, NewGameRules rules)
        {
            if (rules == null) return StartNewGameAs(characterFile);
            if (string.IsNullOrEmpty(characterFile) || !System.IO.File.Exists(characterFile) || !(UiPopups.Screen() is a8k)) return false;
            var f = World.ReadFile.Invoke(null, new object[] { characterFile });
            var sheet = f == null ? null : World.FileSheet.GetValue(f) as au2;
            if (sheet == null) return false;
            var game = bpo.GetServiceOrThrow<cnk>();
            game.arf();     // the new game (mods' NewGame / GameStarted)
            kl.a();
            var g = game.aqu();
            g.a(rules.D);
            if (rules.Custom != null) CustomRules.SetValue(g, rules.Custom);
            sheet.a(rules.X);
            g.a(sheet);
            NewGameOptions.Apply(rules.Mods);
            Log.Write("world: new game started as " + sheet.Name + " (" + System.IO.Path.GetFileName(characterFile) + "), " + rules.Difficulty + ", " + rules.Experience + " experience");
            bpo.GetServiceOrThrow<d4m>().avp(dla.a(TimelapseVertigo.Common.TimelapseWorkflows.StartGameInLocale));
            return true;
        }

        // This game's experience system, the setting chosen on the Rules screen ("Classic" or "Oddity"; null: no game).
        // It names the system, as the game does, not an amount: XP amounts are Xp (Character.Xp, Progression.ModifyXp).
        public static string ExperienceSystemName { get { var g = bpo.GetService<cnk>(); var s = g == null || g.aqu() == null ? null : g.aqu().v(); return s == null ? null : s.e().ToString(); } }
        internal static string StartAs;

        // On the main menu: the game's New Game (its Rules screen: difficulty, XP system), then the game starts with the
        // character in this .char (made earlier, e.g. with OpenCharacterCreation) instead of character creation. False:
        // not on the main menu, or no such file.
        public static bool StartNewGameAs(string characterFile)
        {
            if (string.IsNullOrEmpty(characterFile) || !System.IO.File.Exists(characterFile)) return false;
            StartAs = characterFile;
            if (StartNewGame()) return true;
            StartAs = null;
            return false;
        }

        // h1.a(): character creation about to open. With StartAs: the file's sheet becomes the new game's player and the
        // game starts (as creation's Accept does: cnk.aqu().a(sheet), StartGameInLocale).
        internal static bool CreationOpening()
        {
            var file = StartAs;
            StartAs = null;
            if (file == null) return true;
            try
            {
                var f = World.ReadFile.Invoke(null, new object[] { file });
                var sheet = f == null ? null : World.FileSheet.GetValue(f) as au2;
                if (sheet == null) { Log.Write("world: " + file + " has no player sheet: character creation instead"); return true; }
                bpo.GetServiceOrThrow<cnk>().aqu().a(sheet);
                Log.Write("world: new game started as " + sheet.Name + " (" + System.IO.Path.GetFileName(file) + ")");
                bpo.GetServiceOrThrow<d4m>().avp(dla.a(TimelapseVertigo.Common.TimelapseWorkflows.StartGameInLocale));
                return false;
            }
            catch (Exception ex) { Log.Warn("world: starting as " + file + ": " + ex.Message + "; character creation instead"); return true; }
        }

        // False: character creation offers no Import (the button is hidden, and its dialog doesn't open): only
        // characters made in creation, nothing from another game or modded setup (e.g. a co-op mod's games). False
        // while any mod turns it off (SetCreationImport).
        public static bool CreationImport { get { return !NoImport.On; } }
        // mod turns Import off (allowed: false) or lets it be again (true). Import is off while any mod has it off; a
        // mod's goes when it is switched off or reloaded. Throws ArgumentNullException without a mod.
        public static void SetCreationImport(WorksMod mod, bool allowed) { if (mod == null) throw new ArgumentNullException("mod"); NoImport.Set(mod.Id, !allowed); }
        static readonly ModHold NoImport = new ModHold("Session.CreationImport off");

        // What a character file (.char) has that a game using only these expansions wouldn't: feats and skills of
        // another expansion (their DLC), a level above 25 or specializations without Expedition (the game's veteran
        // levels), items this game's data doesn't have, a newer game version. Read from the file; nothing is built.
        // Empty: it fits. Lines for a player, e.g. "the feat Last Stand (Expedition)"; one line if the file is missing
        // or can't be read. expansions: the expansion ids in use (any case; "xpbl" is Expedition).
        // newOnly: also refuse a character that isn't fresh from creation (level above 1, or any XP).
        public static IList<string> CharacterFileProblems(string path, IEnumerable<string> expansions, bool newOnly = false)
        {
            var problems = new List<string>();
            var on = new HashSet<string>((expansions ?? new string[0]).Select(x => x.ToLowerInvariant()));
            object file;
            try { file = System.IO.File.Exists(path) ? World.ReadFile.Invoke(null, new object[] { path }) : null; }
            catch (Exception ex) { problems.Add("the character file can't be read here (" + (ex.InnerException ?? ex).Message + ")"); return problems; }
            var sheet = file == null ? null : World.FileSheet.GetValue(file) as au2;
            if (sheet == null) { problems.Add("not a character file this game can read"); return problems; }
            if (newOnly)
            {
                var xp = sheet is e3q ? ((e3q)sheet).i() : 0;
                if (sheet.Level > 1 || xp > 0) problems.Add("not a new character (level " + sheet.Level + ", " + xp + " XP): only characters made in creation can join");
            }
            var made = World.FileVersion.GetValue(file) as Version;
            if (made != null && made > dm9.d) problems.Add("made with a newer game version (" + made + ")");
            Func<string, string> dlc = id => Expansions.Name(id);
            foreach (var feat in sheet.Feats)
                if (!string.IsNullOrEmpty(feat.DLC) && !on.Contains(feat.DLC.ToLowerInvariant())) problems.Add("the feat " + FeatName(feat) + " (" + dlc(feat.DLC) + ")");
            foreach (var skill in sheet.Skills)
                if (!string.IsNullOrEmpty(skill.DLC) && !on.Contains(skill.DLC.ToLowerInvariant()) && StatPoints(skill) > 0) problems.Add("the skill " + skill.GetType().Name + " (" + dlc(skill.DLC) + ")");
            if (!on.Contains("xpbl"))
            {
                if (sheet.Level > aiy.bk) problems.Add("level " + sheet.Level + " (above " + aiy.bk + " needs Expedition)");
                if (sheet.Specializations != null && sheet.Specializations.Count > 0 && sheet.Specializations.Values.Sum(v => v.Value) > 0) problems.Add("specializations (Expedition)");
            }
            var unknown = sheet.Bag.z2().Concat(sheet.Gear.i()).Where(i => i != null && i.Definition == null).ToList();
            if (unknown.Count > 0) problems.Add(unknown.Count + " item(s) this game doesn't have");
            return problems;
        }
        static string FeatName(ai8 feat)
        {
            var p = feat.GetType().GetProperty("Name", BindingFlags.Instance | BindingFlags.Public);
            var n = p == null ? null : p.GetValue(feat, null) as string;
            return string.IsNullOrEmpty(n) ? feat.GetType().Name : n;
        }
        // A skill's own points (Stat<int>'s value, "S4:V").
        static int StatPoints(object stat)
        {
            for (var t = stat.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField("b", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (f != null && f.FieldType == typeof(int)) return (int)f.GetValue(stat);
            }
            return 0;
        }

        // In a game: back to the main menu as the in-game menu's Main Menu does (the game's QuitGameFromLocale workflow,
        // without saving). False: not in a game.
        public static bool QuitToMainMenu()
        {
            if (World.Player == null) return false;
            bpo.GetServiceOrThrow<d4m>().avp(dla.a(TimelapseVertigo.Common.TimelapseWorkflows.QuitGameFromLocale));
            Log.Write("world: quitting to the main menu");
            return true;
        }

        // The fight's own release of the game screen's input hold (crp.b: dka.amq), for EndGame.
        static readonly System.Reflection.MethodInfo ReleaseInput = typeof(crp).GetMethod("b", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, Type.EmptyTypes, null);

        // The game's own game over (its death screen: Resume, Load, Quit), now. False, and nothing done: not in a game
        // (no player, as for QuitToMainMenu), no game screen, or the game's game-over method wasn't found.
        public static bool EndGame()
        {
            var screen = bpo.GetService<ps>() as dka;
            if (World.Player == null || screen == null || DeathHooks.End == null) return false;
            // The game calls this when the player has died, which ends any fight. A mod's game over can come with the
            // player alive (co-op: downed at 1 health): the world stops behind the death screen, or the enemies' fight
            // starts and ends again and again (measured: 9 times in a second). Until the next game or load.
            // The death screen comes 2 s after this once no one is in the middle of an action (dka's update: combat
            // phase not bh3.c); frozen, an attack under way never finished and the screen never came (measured: a co-op
            // player downed by a burst). So the fight is ended here, as the game does it then (crp.ahr).
            var m = Combat.Manager;
            try { if (m != null && m.ahg()) m.ahr(); } catch (Exception ex) { Log.Warn("game over: ending the fight: " + ex.Message); }
            // While someone else's turn or an action runs, the fight holds the game screen's input (crp -> dka.amp: the
            // wait cursor, every click and key on the screen and its windows swallowed); its next update gives it back,
            // which a frozen world never has: the death screen's buttons did nothing when the game ended in an enemy's
            // attack (measured: dka's hold at 1). Given back here, as that update would.
            try { if (m != null && ReleaseInput != null) ReleaseInput.Invoke(m, null); } catch (Exception ex) { Log.Warn("game over: the fight's input hold: " + ex.Message); }
            Simulation.FrozenHold.Set("UnderRailWorks", true); DeathHooks.FrozeForEnd = true;
            DeathHooks.End.Invoke(screen, null);
            return true;
        }
    }

    // A new game's rules chosen on the game's Rules screen (Session.ChooseNewGameRules): kept to start a game with them.
    public sealed class NewGameRules
    {
        internal NewGameRules() { }
        internal TimelapseVertigo.Rules.GameDifficulty D;
        internal TimelapseVertigo.Rules.Characters.ExperienceSystem X;
        internal object Custom;
        internal List<KeyValuePair<string, object>> Mods;
        // The chosen difficulty as the game names it: "Easy", "Normal", "Hard", "Dominating" or "Custom".
        public string Difficulty { get { return D.ToString(); } }
        // The chosen experience system: "Classic" or "Oddity" (the setting, as Session.ExperienceSystemName).
        public string Experience { get { return X.ToString(); } }
        // The Mods tab's values, "<mod>/<key>" -> value: an int (a toggle, a slider), or a string (a dropdown's value).
        public IDictionary<string, object> ModValues { get { return (Mods ?? new List<KeyValuePair<string, object>>()).ToDictionary(kv => kv.Key, kv => kv.Value); } }
    }
}
