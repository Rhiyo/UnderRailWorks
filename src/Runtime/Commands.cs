// UnderRailWorks: commands in the game's developer console (the ` key in game; SMAPI and tModLoader have their own
// consoles, UnderRail has one built in). The game's side: the console (ci3.k() opens j9) runs a line with bdg.c(line),
// which looks the first word up in its command table; Works answers its own and the mods' commands first, in a prefix,
// and prints with the console's bdg.a(format) (markup: [cmd] [val] [param] [war] [error]).
//   Commands.Add(this, "mymod.heal", "mymod.heal [amount]: heals the player", run => { ... run[0] ...; return "healed"; });
// Works' own: works (lists mods' commands), works.give <item path> [count], works.spawn <blueprint> [hostile],
// works.var <name> [value], works.mods, works.content (writes UnderRailWorks-content.txt), works.dialog <name>.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // A console command as it runs (Commands.Add's run gets it): the words after its name (quotes keep spaces), in
    // order: run[0], run.Count, or as a list (string.Join(" ", run), run.Skip(1)); and the line as typed.
    public sealed class CommandRun : IReadOnlyList<string>
    {
        readonly string[] words;
        internal CommandRun(string name, string[] words, string line) { Name = name; this.words = words; Line = line; }
        // The command's name as typed (any case).
        public string Name { get; private set; }
        // The whole line, name included, as it was run (after Commands.Running's handlers).
        public string Line { get; private set; }
        // How many words follow the name.
        public int Count { get { return words.Length; } }
        // The word at index after the name (0: the first); IndexOutOfRangeException past Count.
        public string this[int index] { get { return words[index]; } }
        // The words after the name, a copy.
        public string[] ToArray() { return (string[])words.Clone(); }
        // The words after the name, in order (foreach, LINQ).
        public IEnumerator<string> GetEnumerator() { return ((IEnumerable<string>)words).GetEnumerator(); }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() { return words.GetEnumerator(); }
    }

    // The game's developer console: mods' own commands, running a line and printing to it.
    public static class Commands
    {
        static string lastTestLobby;     // works.online join: the lobby works.online host made
        static bool onlineTest;          // works.online's log handlers added (on its first use)
        sealed class Command { public string Mod, Name, Help; public bool Test; public Func<CommandRun, string> Run; }
        static readonly Dictionary<string, Command> all = new Dictionary<string, Command>(StringComparer.OrdinalIgnoreCase);

        // Works' own commands for its tests (help marked "(tests)": works.newgame, works.tradebuy...) exist only in a test
        // run (UNDERRAILWORKS_TEST=1, which the run-underrail skill's launch.sh sets): otherwise the console doesn't run
        // them and the "works" list doesn't show them, so players never meet them (and guides can't come to depend on
        // them). Not with Dev Tools either: Dev Tools changes nothing without its own launch option (mods/DevTools/NOTES.md).
        // Logged once at start (Builtins); nomods.sh checks a run without the variable.
        internal static bool TestCommandsOn { get { return TestRun; } }
        static readonly bool TestRun = Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST") == "1";
        static bool Usable(Command c) { return !c.Test || TestCommandsOn; }

        // A console command: run gets the CommandRun (the words after the name, the line) and returns a line to print
        // (or null). Name it after the mod ("mymod.heal"): mods' commands are tried before the game's, so a plain name
        // could hide one of the game's. Names ignore case; no spaces. The same name again from the same mod replaces its
        // command. A name another mod has is refused (the first stays; an error on this mod's card naming both: false),
        // as is "works" and any "works." name (Works' own). help is the line the "works" command lists. If run throws,
        // the console shows "<name> failed: ..." and the mod's error is reported. Gone when the mod is switched off or
        // reloaded. Throws ArgumentNullException without a mod, name or run.
        public static bool Add(WorksMod mod, string name, string help, Func<CommandRun, string> run)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            if (string.IsNullOrEmpty(name)) throw new ArgumentNullException("name");
            if (run == null) throw new ArgumentNullException("run");
            if (name.Any(char.IsWhiteSpace)) { ModProblems.ContentError(mod.Id, "console command \"" + name + "\": a name has no spaces"); return false; }
            if (name.Equals("works", StringComparison.OrdinalIgnoreCase) || name.StartsWith("works.", StringComparison.OrdinalIgnoreCase))
            { ModProblems.ContentError(mod.Id, "console command " + name + ": \"works\" names are Works' own (name it after the mod)"); return false; }
            return Add(mod.Id, name, help, run);
        }
        internal static bool Add(string mod, string name, string help, Func<CommandRun, string> run)
        {
            Command had;
            if (all.TryGetValue(name, out had) && !string.Equals(had.Mod, mod, StringComparison.OrdinalIgnoreCase))
            {
                ModProblems.ContentError(mod, "console command " + name + ": " + had.Mod + " has a command with that name (" + had.Mod + "'s stays)");
                return false;
            }
            all[name] = new Command { Mod = mod, Name = name, Help = help, Run = run, Test = mod == "UnderRailWorks" && help != null && help.Contains("(tests)") };
            return true;
        }
        // Takes back mod's command name. False: mod has no command with that name.
        public static bool Remove(WorksMod mod, string name)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            Command had;
            if (name == null || !all.TryGetValue(name, out had) || !string.Equals(had.Mod, mod.Id, StringComparison.OrdinalIgnoreCase)) return false;
            all.Remove(name);
            return true;
        }
        internal static void Forget(string mod) { foreach (var k in all.Where(kv => string.Equals(kv.Value.Mod, mod, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList()) all.Remove(k); }

        // Every console command Works and the mods added (what the "works" command lists), sorted by name. Not the
        // game's own commands, nor Works' test commands outside a test run (Commands.TestCommandsOn).
        public static IList<ConsoleCommand> All { get { return all.Values.Where(Usable).OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Select(c => new ConsoleCommand { Name = c.Name, Help = c.Help, Mod = c.Mod }).ToList(); } }

        // Before any console line runs (typed in the console, or Commands.Execute): Cancel stops it (nothing runs),
        // and a handler may change Line to run another line instead (a mod's command or the game's own).
        public static readonly Hook<Action<ConsoleLine>> Running = new Hook<Action<ConsoleLine>>("Commands.Running");

        // Opens the game's console (as its ` key does; in game only).
        public static void OpenConsole() { var hud = Hud.Current; if (hud != null) hud.k(); }
        // Closes the game's console (in game only; nothing happens when it isn't open or there's no game).
        public static void CloseConsole() { var hud = Hud.Current; if (hud != null) CloseField.Invoke(hud, null); }
        static readonly MethodInfo CloseField = typeof(ci3).GetMethod("j", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);

        // Prints a line in the console.
        public static void Print(string text) { try { bdg.a("{0}", text); } catch { } }

        // Runs a console line from code: a mod's or Works' command, else the game's own (e.g. "playerGiveXp 100").
        public static void Execute(string line)
        {
            if (Run(ref line)) return;
            executing = true;     // the game's own: Running already ran for this line
            try { var c = typeof(bdg).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).First(m => m.Name == "c" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string)); c.Invoke(null, new object[] { line }); }
            catch (Exception ex) { Log.Warn("console: " + line + ": " + ex.Message); }
            finally { executing = false; }
        }
        [ThreadStatic] static bool executing;

        // A console line: Running's handlers, then a mod's or Works' command. True: done here (cancelled, or a command
        // of ours ran); false: the game's own runs it (line as the handlers left it).
        internal static bool Run(ref string line)
        {
            if (executing) return false;
            if (Running.Any)
            {
                var e = new ConsoleLine { Line = line };
                Running.Run(h => h(e));
                if (e.Cancelled) { Log.Write("console: " + line + ": cancelled by " + (e.CancelledBy == null ? "a" : e.CancelledBy + "'s") + " Commands.Running handler"); return true; }
                if (e.Line != line) { Log.Write("console: " + line + ": changed to " + e.Line + " by a Commands.Running handler"); line = e.Line ?? ""; }
            }
            var words = Split(line);
            Command c;
            if (words.Count == 0 || !all.TryGetValue(words[0], out c) || !Usable(c)) return false;
            var was = ModScope.Current; ModScope.Current = c.Mod;
            try { var r = c.Run(new CommandRun(words[0], words.Skip(1).ToArray(), line)); if (r != null) { Print(r); Log.Write("console: " + line + " -> " + r); } }
            catch (Exception ex) { Print("[error]" + c.Name + " failed: " + ex.Message); ModErrors.Report(c.Mod, "command " + c.Name, ex); Log.Write("commands: " + c.Name + ": " + ex); }
            finally { ModScope.Current = was; }
            return true;
        }

        static List<string> Split(string line)
        {
            var r = new List<string>(); var cur = new System.Text.StringBuilder(); bool q = false, any = false;
            foreach (var ch in line ?? "")
            {
                if (ch == '"') { q = !q; any = true; continue; }
                if (char.IsWhiteSpace(ch) && !q) { if (any) r.Add(cur.ToString()); cur.Clear(); any = false; continue; }
                cur.Append(ch); any = true;
            }
            if (any) r.Add(cur.ToString());
            return r;
        }

        internal static void Builtins()
        {
            Add("UnderRailWorks", "works", "works: every console command Works and the mods added", a => string.Join("\n", All.Select(x => "[cmd]" + x.Name + "[/cmd]  " + x.Help + "  (" + x.Mod + ")")));
            Add("UnderRailWorks", "works.give", "works.give <item path> [count]: into the player's bag", a =>
            {
                if (a.Count == 0) return "[error]works.give <item path> [count]";
                if (World.Player == null) return "[error]no game";
                int n = 1;
                if (a.Count > 1 && (!int.TryParse(a[1], out n) || n <= 0)) return "[error]count: a number above 0";
                return World.Player.Inventory.Add(a[0], n) ? "gave " + n + " " + (Items.Name(a[0]) ?? a[0]) : "[error]no item " + a[0];
            });
            Add("UnderRailWorks", "works.spawn", "works.spawn <blueprint> [hostile]: next to the player (gone when you leave)", a =>
            {
                if (a.Count == 0) return "[error]works.spawn <blueprint> [hostile]";
                if (World.Player == null) return "[error]no game";
                var p = World.Player.Position;
                var t = World.FreeTilesNear((int)p.X, (int)p.Y, 4).Skip(2).FirstOrDefault();
                var c = World.Spawn(a[0], t.X, t.Y, a.Count > 1 && a[1].StartsWith("h", StringComparison.OrdinalIgnoreCase));
                return c == null ? "[error]couldn't spawn " + a[0] : "spawned " + c.Name + " at " + t.X + "," + t.Y;
            });
            // Tests: finish a new game's character creation without the point checks (a character made for co-op, etc.).
            // Tests: a new game from the main menu without the Rules screen (default rules): creation opens; works.accept starts it.
            // Tests: Party's switches by name (to find which one a behaviour comes from).
            Add("UnderRailWorks", "works.partyrule", "works.partyrule <name> <on|off>: (tests) hold one of the party rules on for Works, or let Works' hold go (Party.SetRule: TriggersCountMembers, Safeguards...)", a =>
            {
                PartyRule rule;
                if (a.Count < 2 || !Enum.TryParse(a[0], true, out rule) || !Enum.IsDefined(typeof(PartyRule), rule)) return "works.partyrule <" + string.Join("|", Enum.GetNames(typeof(PartyRule))) + "> <on|off>";
                Party.HoldRule("UnderRailWorks", rule, a[1] == "on");
                return rule + " " + (a[1] == "on" ? "on" : "off");
            });
            // Diagnostics: the world view (where it's drawn, its size, the camera's centre and zoom).
            Add("UnderRailWorks", "works.view", "works.view: the world view's place and size on screen, the camera's centre and zoom", a =>
            {
                var hud = Hud.Current;
                var f = hud == null ? null : (typeof(ci3).GetField("m_t", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) ?? typeof(ci3).GetField("t", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic));
                var v = f == null ? null : f.GetValue(hud) as euz;
                if (v == null) return "no world view";
                var at = UnderrailDropdownScroll.LocationOf(v);
                var c = Camera.Center;
                return "view at " + UnderrailDropdownScroll.X(at) + "," + UnderrailDropdownScroll.Y(at) + " size " + UnderrailDropdownScroll.W(v.Size) + "x" + UnderrailDropdownScroll.H(v.Size) + ", centre " + (c.HasValue ? c.Value.X + "," + c.Value.Y : "?") + ", height " + Camera.Height + (World.Player != null ? " (player at " + World.Player.Position.X + "," + World.Player.Position.Y + "," + World.Player.Position.Z + ", opacity " + World.Player.Opacity + ", entity at " + ((b0b)World.Player.Entity).aj() + ")" : "") + ", box " + Camera.BoxText + ", zoom " + Camera.Zoom + ", screen " + (hud == null ? "?" : UnderrailDropdownScroll.W(hud.Size) + "x" + UnderrailDropdownScroll.H(hud.Size));
            });
            // Tests: the combat manager's state (its fields, the turn order with AP/MP).
            Add("UnderRailWorks", "works.crp", "works.crp: (tests) the combat manager's state", a =>
            {
                var m = Combat.Manager;
                if (m == null) return "none";
                var sb = new System.Text.StringBuilder();
                foreach (var f in typeof(crp).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public))
                {
                    var v = f.GetValue(m);
                    if (v == null || v.GetType().IsPrimitive || v is Enum || v is Guid || Nullable.GetUnderlyingType(f.FieldType) != null) sb.Append(f.Name).Append('=').Append(v == null ? "null" : v.ToString()).Append(' ');
                    else if (v is System.Collections.ICollection) sb.Append(f.Name).Append("#").Append(((System.Collections.ICollection)v).Count).Append(' ');
                }
                var list = (System.Collections.Generic.List<d4n>)typeof(crp).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).First(f => f.FieldType == typeof(System.Collections.Generic.List<d4n>)).GetValue(m);
                foreach (var e in list) { var fa = Combat.Fighter(e); var c = fa == null ? null : Character.Of(fa.a8()); sb.Append("| ").Append(c == null ? "?" : c.Name).Append(" ap ").Append(Combat.Ap(e)).Append(" mp ").Append(Combat.Mp(e)); }
                return sb.ToString();
            });
            // Tests: the controls on screen whose text contains this (their type chain from the screen).
            Add("UnderRailWorks", "works.findtext", "works.findtext <text>: (tests) controls showing that text, with their parents' types and their middle on screen (pixels)", a =>
            {
                var want = string.Join(" ", a);
                var root = UiPopups.Screen();
                if (root == null) return "no screen";
                var found = new System.Collections.Generic.List<string>();
                System.Action<euz, string> walk = null;
                walk = (c, path) =>
                {
                    var here = path + "/" + c.GetType().Name;
                    var p = c.GetType().GetProperty("Text", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
                    var t = p == null || p.PropertyType != typeof(string) ? null : p.GetValue(c, null) as string;
                    if (t != null && t.IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var at = c.at(); var px = UiScaleFix.ToScreen(new Microsoft.Xna.Framework.Point(at.X + UnderrailDropdownScroll.W(c.Size) / 2, at.Y + UnderrailDropdownScroll.H(c.Size) / 2));
                        found.Add(here + " \"" + t + "\"" + (c.Visible ? " at " + px.X + " " + px.Y : " (hidden)"));
                    }
                    foreach (var ch in c.Controls.Cast<euz>().ToList()) walk(ch, here);
                };
                walk(root, "");
                return found.Count + ": " + string.Join(" | ", found.ToArray());
            });
            Add("UnderRailWorks", "works.tooltip", "works.tooltip: (tests) the tooltip showing now", a => Widgets.TipState());
            // Tests: where a character is on screen (pixels), to click it like a player.
            Add("UnderRailWorks", "works.screenof", "works.screenof <name>: (tests) the character's place on screen in pixels (its middle)", a =>
            {
                var name = string.Join(" ", a);
                var c = World.Characters.FirstOrDefault(x => x.Name == name);
                if (c == null) return "no " + name;
                var sb = c.ScreenBounds;
                if (sb == null) return "not on screen";
                var b = sb.Value;
                var p = UiScaleFix.ToScreen(new Microsoft.Xna.Framework.Point(b.X + b.Width / 2, b.Y + b.Height / 2));
                return "screen " + name + " " + p.X + " " + p.Y;
            });
            // Tests: the same for any object by its id (doors, containers, characters), to click it like a player. The first
            // call starts tracking where things are drawn: ask again a frame later.
            Add("UnderRailWorks", "works.screenofid", "works.screenofid <id start>: (tests) a door's, container's or character's place on screen in pixels", a =>
            {
                var id = a.Count > 0 ? a[0] : "";
                if (id.Length == 0) return "which id?";
                b0b e = World.Doors.Where(d => d.EntityId.StartsWith(id)).Select(d => (b0b)d.Entity).FirstOrDefault()
                    ?? World.Containers.Where(c => c.EntityId.StartsWith(id)).Select(c => (b0b)c.Game.a8()).FirstOrDefault()
                    ?? World.Characters.Where(c => c.Entity != null && c.Entity.qe().ToString().StartsWith(id)).Select(c => c.Entity).FirstOrDefault();
                if (e == null) { var zone = Areas.CurrentZone(); if (zone != null && zone.Areas != null) e = zone.Areas.Where(x => x != null && x.Entities != null).SelectMany(x => x.Entities).OfType<b0b>().FirstOrDefault(x => x.qe().ToString().StartsWith(id)); }
                if (e == null) return "no " + id;
                // Characters are tracked as drawn; other objects: their tile (its middle is on the object's foot).
                var sb = World.ScreenBoundsOf(e);
                if (sb == null) { var at = e.aj(); sb = World.TileBounds(new Microsoft.Xna.Framework.Point((int)at.X, (int)at.Y)); }
                if (sb == null) return "not on screen";
                var b = sb.Value;
                var p = UiScaleFix.ToScreen(new Microsoft.Xna.Framework.Point(b.X + b.Width / 2, b.Y + b.Height / 2));
                return "screen " + id + " " + p.X + " " + p.Y;
            });
            // Tests: what can be used near the player (beds, terminals, levers, doors...: the "use" aspect bim), with ids.
            Add("UnderRailWorks", "works.usables", "works.usables [radius]: (tests) usable objects near the player: id, name, kind, tile", a =>
            {
                int r; if (a.Count == 0 || !int.TryParse(a[0], out r)) r = 12;
                var p = World.Player; var zone = Areas.CurrentZone();
                if (p == null || zone == null || zone.Areas == null) return "no game";
                var at = p.Position; var found = new List<string>();
                foreach (var area in zone.Areas)
                    if (area != null && area.Entities != null) foreach (var e in area.Entities)
                    {
                        var c = e as c5x; var use = c == null ? null : c.GetAspect<bim>();
                        if (use == null || c.GetAspect<amc>() != null) continue;
                        var m = c.aj();
                        if (Math.Abs(m.X - at.X) + Math.Abs(m.Y - at.Y) > r) continue;
                        found.Add(c.qe().ToString() + " " + c.y8() + " (" + use.GetType().Name + ") @" + (int)m.X + "," + (int)m.Y);
                    }
                Log.Write("usables: " + string.Join("; ", found.ToArray()));
                return found.Count + " usables";
            });
            Add("UnderRailWorks", "works.newgame", "works.newgame: (tests) on the main menu, character creation for a new game (default rules); works.accept <name> starts it", a =>
                Session.OpenCharacterCreation(null) ? "character creation" : "not on the main menu");
            Add("UnderRailWorks", "works.accept", "works.accept <name>: (tests) in character creation, name the character and accept it as it is", a =>
            {
                var screen = UiPopups.Screen() as iw;
                if (screen == null) return "not in character creation";
                if (a.Count > 0) ((e3q)screen.g()).Name = string.Join(" ", a);
                typeof(amm).GetMethod("a", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(cku) }, null).Invoke(screen, new object[] { cku.a });
                screen.z();
                return "accepted";
            });
            Add("UnderRailWorks", "works.var", "works.var <name> [value]: read or write a global variable (saved)", a =>
            {
                if (a.Count == 0) return "[error]works.var <name> [value]";
                if (a.Count > 1) { int i; bool b; if (int.TryParse(a[1], out i)) Variables.Global.Set(a[0], i); else if (bool.TryParse(a[1], out b)) Variables.Global.Set(a[0], b); else Variables.Global.Set(a[0], a[1]); }
                return a[0] + " = " + (Variables.Global.Get<object>(a[0], null) ?? "(unset)");
            });
            Add("UnderRailWorks", "works.config", "works.config <mod> [setting] [value]: a mod's settings, one setting, or set it (as Accept in Options -> Works)", a =>
                a.Count == 0 ? "works.config <mod> [setting] [value]" : ModConfig.Console(a[0], a.Count > 1 ? a[1] : null, a.Count > 2 ? string.Join(" ", a.Skip(2).ToArray()) : null));
            Add("UnderRailWorks", "works.mods", "works.mods: the mods and their state", a => string.Join("\n", ModLoader.Mods.Select(m => m.Name + " " + m.VersionText + ": " + (m.Loaded ? "loaded" : m.Enabled ? "not loaded (" + m.Error + ")" : "off") + (m.Failures > 0 ? ", " + m.Failures + " errors" : ""))));
            Add("UnderRailWorks", "works.mod", "works.mod on|off <mod id>: switch a mod on or off now, with what it requires or what requires it. Refused in a game, so in the console (open only in a game) it always is: switch mods on the main menu's Mods screen; this command is for test runs' main-menu commands", a =>
            {
                if (a.Count < 2 || (a[0] != "on" && a[0] != "off")) return "works.mod on|off <mod id>";
                var m = ModLoader.Find(a[1]);
                if (m == null) return "[error]no mod " + a[1];
                var also = new List<string>();
                var r = a[0] == "on" ? ModLoader.SwitchOn(m.Id, also) : ModLoader.SwitchOff(m.Id, also);
                return r != null ? "[error]" + m.Id + ": " + r : m.Id + " switched " + a[0] + (also.Count > 0 ? ", with " + string.Join(", ", also.ToArray()) : "");
            });
            Add("UnderRailWorks", "works.drawtrace", "works.drawtrace [frames]: the next frames of the world step by step (every layer, who coloured, routed or drew it, post-processing) into drawtrace.txt", a => DrawTrace.Start(a.Count > 0 ? int.Parse(a[0]) : 1));
            Add("UnderRailWorks", "works.drawstats", "works.drawstats: what mods' drawing did since the last call (layers coloured, routed and drawn by mods, tile marks)", a => WorldDraw.Stats());
            Add("UnderRailWorks", "works.health", "works.health: versions, parts that didn't start, patch errors, mods with problems (for bug reports)", a =>
            {
                var lines = new List<string>();
                lines.Add("UnderRailWorks " + FixVersion.Shown + ", game " + WorksApi.GameVersion + " (made for " + WorksApi.MadeForGameVersion + "), .NET " + Environment.Version);
                lines.Add("parts that didn't start: " + (WorksApi.Unavailable.Count == 0 ? "none" : string.Join(", ", WorksApi.Unavailable.ToArray())) + "; game members not found: " + WorksHealth.MissingNames + "; patch errors: " + PatchGuard.Count);
                foreach (var m in ModLoader.Mods.Where(m => m.Error != null || m.Warning != null || m.Failures > 0))
                    lines.Add(m.Id + " " + m.VersionText + ": " + (m.Error != null ? "not loaded: " + m.Error : m.Failures > 0 ? m.Failures + " errors (last: " + m.LastFailure + ")" : "note: " + m.Warning));
                var text = string.Join("\n", lines.ToArray());
                Log.Write("health:\n" + text); return text;
            });
            Add("UnderRailWorks", "works.memory", "works.memory <name>: whom an NPC's AI has noticed (debugging)", a =>
            {
                var c = a.Count == 0 ? null : World.Characters.FirstOrDefault(x => string.Equals(x.Name, string.Join(" ", a), StringComparison.OrdinalIgnoreCase));
                var ai = c == null ? null : (c.Entity as c5x)?.GetAspect<bm6>();
                if (ai == null) return "no such NPC";
                var lines = new List<string>();
                foreach (var kv in new bzv(ai.y6()).a()) { var e = kv.Value == null ? null : kv.Value.e(); lines.Add((e == null ? "?" : Character.Of(e.a8()).Name) + " [" + kv.Key + "]: " + kv.Value.a().f() + (kv.Value.b() ? ", seen now" : "") + (e != null && e.aa().Passive ? ", passive" : "")); }
                var t = Ai.CurrentTarget(c);
                var text = "party ids: " + string.Join(", ", Party.Members.Select(m => m.Name + " " + m.EntityId).ToArray()) + "; " + c.Name + " remembers " + (lines.Count == 0 ? "nobody" : string.Join("; ", lines.ToArray())) + "; target " + (t == null ? "none" : t.Name);
                Log.Write(text); return text;
            });
            Add("UnderRailWorks", "works.body", "works.body <name>: a character's footprint and size (debugging)", a =>
            {
                var c = World.Player == null || a.Count == 0 ? null : World.CharactersNear(World.Player.Position, 100).FirstOrDefault(x => x.Name != null && x.Name.IndexOf(a[0], StringComparison.OrdinalIgnoreCase) >= 0);
                if (c == null) return "nobody";
                var e = c.Entity; var z = typeof(b0b).GetField("z").GetValue(e);
                var line = c.Name + ": footprint " + (z == null ? "none" : z.ToString()) + ", size " + e.Size + ", sheet " + c.HasPlayerSheet + ", state " + typeof(b0b).GetField("j").GetValue(e) + ", in combat " + c.IsInCombat + ", sight " + c.SightRange + ", XP " + c.Xp + ", level " + c.Level;
                Log.Write(line); return line;
            });
            // Trading from the console, for tests: buy puts the merchant's item into its offer; accept presses Trade without
            // the game's check that the offers balance.
            Add("UnderRailWorks", "works.tradebuy", "works.tradebuy <item code> [stacks]: in the open barter window, the merchant's item into its offer (tests)", a => a.Count < 1 ? "works.tradebuy <item code> [stacks]" : Trade.TestBuy(a[0], a.Count > 1 ? int.Parse(a[1]) : 0));
            Add("UnderRailWorks", "works.tradeoffer", "works.tradeoffer <item code> [stacks]: your item into your offer (tests)", a =>
            {
                var p = World.Player; var it = p == null || a.Count < 1 ? null : p.Inventory.Items.FirstOrDefault(i => i.Code == a[0]);
                try { return it != null && Trade.Offer(it, a.Count > 1 ? int.Parse(a[1]) : 0) ? "offered " + a[0] : "can't offer that"; }
                catch (Exception ex) { Log.Warn("tradeoffer: " + (ex.InnerException ?? ex)); return "failed"; }
            });
            Add("UnderRailWorks", "works.tradeaccept", "works.tradeaccept: presses Trade in the open barter window, without the balance check (tests)", a => Trade.TestAccept());
            Add("UnderRailWorks", "works.charcheck", "works.charcheck <file.char> [expansion ids...]: what that character has that a game with only those expansions doesn't", a =>
            {
                if (a.Count < 1) return "works.charcheck <file.char> [xpbl xphw]";
                var p = Session.CharacterFileProblems(a[0], a.Skip(1));
                var r = "charcheck " + System.IO.Path.GetFileName(a[0]) + ": " + (p.Count == 0 ? "fits" : string.Join("; ", p.ToArray()));
                Log.Write(r); return r;
            });
            Add("UnderRailWorks", "works.reactions", "works.reactions: (tests) NPC AI steps that look at the player, and how often they reacted to another party member", a => PartyHooks.ReactionReport());
            Add("UnderRailWorks", "works.armorcheck", "works.armorcheck: (tests) the game's faction-armour conditions (CAU, Tchortist, not Gray Army) as they answer now, and for the player alone", a => PartyHooks.ArmorReport());
            Add("UnderRailWorks", "works.online", "works.online [info|host <n>|members|friends|self <text>|leave]: Steam / GOG play-together (testing)", a =>
            {
                if (!onlineTest)     // its log handlers only once used: until a mod uses Online, it asks the store nothing
                {
                    onlineTest = true;
                    Online.Hosted.Add("UnderRailWorks", l => { lastTestLobby = l.Lobby; Log.Write("online test: hosted " + l.Lobby); });
                    Online.Entered.Add("UnderRailWorks", l => Log.Write("online test: entered " + l.Lobby + ", host " + l.Owner));
                    Online.Received.Add("UnderRailWorks", m => Log.Write("online test: received " + m.Data.Length + " bytes from " + m.From + (m.Data.Length < 100 ? ": " + System.Text.Encoding.UTF8.GetString(m.Data) : "")));
                    Online.Failed.Add("UnderRailWorks", f => Log.Write("online test: failed " + f.Step + ": " + f.Reason));
                }
                var what = a.Count > 0 ? a[0] : "info";
                string r;
                switch (what)
                {
                    case "host": r = Online.Host(a.Count > 1 ? int.Parse(a[1]) : 4) ? "making a lobby" : "can't"; break;
                    case "members": r = string.Join(", ", Online.Members().Select(m => m.ToString()).ToArray()); break;
                    case "friends": r = "friends hosting: " + string.Join(", ", Online.FriendsHosting().Select(m => m + " lobby " + m.Lobby).ToArray()); break;
                    case "self": r = Online.Send(Online.MyId, System.Text.Encoding.UTF8.GetBytes(a.Count > 1 ? string.Join(" ", a.Skip(1).ToArray()) : "hello")) ? "sent to myself" : "not sent"; break;
                    case "big": r = Online.Send(Online.MyId, new byte[int.Parse(a.Count > 1 ? a[1] : "600000")]) ? "sent a big one to myself" : "not sent"; break;
                    case "leave": Online.Leave(); r = "left"; break;
                    case "join": r = Online.Join(a.Count > 1 ? a[1] : lastTestLobby) ? "joining" : "can't"; break;
                    default: r = Online.Available ? Online.Service + " as " + Online.MyName + " (" + Online.MyId + ")" + (Online.Lobby == null ? "" : ", lobby " + Online.Lobby + (Online.IsHosting ? " (hosting)" : "")) : "no store"; break;
                }
                Log.Write("online test: " + r);
                return r;
            });
            Add("UnderRailWorks", "works.export", "works.export: export the player character (for a new game's Import)", a => World.ExportPlayer() ? "exported" : "[error]no game");
            Add("UnderRailWorks", "works.perf", "works.perf [seconds]: time each mod's handlers for a while (default 10 s), then list the busiest (also in the log)", a =>
            {
                double s = 10; if (a.Count > 0) double.TryParse(a[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out s);
                Profiler.Start(Math.Max(1, s));
                return "profiling for " + s + " s";
            });
            Add("UnderRailWorks", "works.reload", "works.reload: re-reads mods' pictures, texture packs, translations and settings; works.reload <mod id>: also loads its code again; works.reload code: every mod whose DLL changed", a =>
            {
                if (a.Count > 0 && a[0].Equals("code", StringComparison.OrdinalIgnoreCase)) { int c = ModReloader.RequestChanged(); return c == 0 ? "no mod's DLL changed" : c + " mod(s) to reload"; }
                if (a.Count > 0) { ModReloader.Request(a[0]); return null; }     // on the next update, outside the console's command
                AssetStore.ReloadFiles();
                Translations.Forget();
                int n = 0;
                foreach (var s in ModSettings.Every) s.ReadAgain();     // the files first: Reload reads from these
                foreach (var c in ModConfig.All) { c.Reload(); n++; }
                return "reloaded pictures and translations, settings of " + n + " mods";
            });
            Add("UnderRailWorks", "works.patches", "works.patches [owner]: Harmony patches on the game by owner (Works, each mod), or one owner's patched methods", a =>
            {
                var rows = new List<KeyValuePair<string, string>>();
                foreach (var m in HarmonyLib.Harmony.GetAllPatchedMethods())
                {
                    var info = HarmonyLib.Harmony.GetPatchInfo(m);
                    if (info == null) continue;
                    foreach (var p in info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers))
                        rows.Add(new KeyValuePair<string, string>(p.owner, m.DeclaringType.Name + "." + m.Name));
                }
                string text = a.Count > 0
                    ? string.Join(", ", rows.Where(r => r.Key.EndsWith(a[0], StringComparison.OrdinalIgnoreCase)).Select(r => r.Value).ToArray())
                    : string.Join(", ", rows.GroupBy(r => r.Key).Select(g => g.Key + " " + g.Count()).ToArray());
                Log.Write("patches: " + text);
                return text.Length == 0 ? "none" : text;
            });
            Add("UnderRailWorks", "works.dialog", "works.dialog <name>: writes an outline of a game dialog (lines, conditions, effects), e.g. works.dialog characters\\cc_jyles", a => a.Count == 0 ? "which dialog?" : "written: " + (Dialogs.WriteDescription(a[0]) ?? "no such dialog"));
            Add("UnderRailWorks", "works.split", "works.split: (tests) the game's own split-stack popup (for comparing Ui.AskNumber)", a => { CloseConsole(); UiPopups.RawSplit(10); return "split"; });
            Add("UnderRailWorks", "works.saveconfig", "works.saveconfig <hotkey> <key>: (tests) binds one of the game's actions to a key and saves the game's settings (config.dat) with the game's own writer, as Accept in its options does", a =>
            {
                var game = bpo.GetService<cnk>();
                if (game == null || a.Count < 2) return "usage: works.saveconfig Inventory F11";
                TimelapseVertigo.Common.Settings.Hotkey hk; Microsoft.Xna.Framework.Input.Keys key;
                if (!Enum.TryParse(a[0], true, out hk) || !Enum.TryParse(a[1], true, out key)) return "unknown hotkey or key";
                var settings = game.aq1();
                settings.e().c()[hk] = key;
                game.arb(settings);
                return "config saved: " + hk + " = " + Keybinds.GameKey(a[0]);
            });
            Add("UnderRailWorks", "works.uisize", "works.uisize <Auto|Classic|Small|Large|Huge>: (tests) sets the game's interface size as the Options screen does (saved, the interface laid out again)", a =>
            {
                var game = bpo.GetService<cnk>();
                TimelapseVertigo.Common.Settings.UiSize size;
                if (game == null || a.Count < 1 || !Enum.TryParse(a[0], true, out size)) return "usage: works.uisize Classic";
                var settings = game.aq1();
                settings.b().b(size);     // a6t's interface size (I39:IS)
                game.arb(settings);
                // As the Options screen after Accept when the interface size changed: the interface laid out again.
                bl9.b(); var screen = bpo.GetService<ps>(); if (screen != null) screen.anc();
                return "interface size saved: " + size;
            });
            Add("UnderRailWorks", "works.gamecode", "works.gamecode <name> [member] | of <scrambled type> | check: the game's code under stable names (GameCode)", a =>
            {
                if (a.Count == 0) return "map " + (GameCode.MapVersion ?? "none") + (GameCode.Available ? "" : " (unavailable)");
                if (a[0] == "check") return GameCode.CheckAll();
                if (a[0] == "of" && a.Count > 1) { var t = typeof(cnk).Assembly.GetType(a[1].Replace('/', '+'), false); return t == null ? "no such type" : a[1] + " = " + (GameCode.NameOf(t) ?? "?"); }
                if (a.Count > 1) { var m = (System.Reflection.MemberInfo)GameCode.Field(a[0], a[1]) ?? GameCode.Method(a[0], a[1]); return m == null ? "not found" : a[0] + "." + a[1] + " = " + m.DeclaringType.FullName + "." + m.Name + " " + m; }
                var ty = GameCode.Type(a[0]); return ty == null ? "not found" : a[0] + " = " + ty.FullName;
            });
            Add("UnderRailWorks", "works.content", "works.content: writes UnderRailWorks-content.txt (item paths, blueprints, stores...)", a => "written: " + ContentIndex.Write());
        }
    }
}

namespace UnderRailWorks
{
    // A console command Works or a mod added (Commands.All).
    public sealed class ConsoleCommand
    {
        internal ConsoleCommand() { }
        // Its name, the line's first word (names ignore case).
        public string Name { get; internal set; }
        // The help line it was added with (what the "works" command lists).
        public string Help { get; internal set; }
        // The id of the mod that added it ("UnderRailWorks" for Works' own).
        public string Mod { get; internal set; }
    }

    // Arguments of Commands.Running: a console line about to run (Cancel(): no command runs, nothing is printed).
    public sealed class ConsoleLine : Cancellable
    {
        internal ConsoleLine() { }
        // The line as typed or passed to Commands.Execute; set it to run another line instead.
        public string Line { get; set; }
    }
}

namespace UnderRailWorks.Internal
{
    static class CommandHooks
    {
        static bool Line(ref string __0) { try { return !Commands.Run(ref __0); } catch { return true; } }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            Commands.Builtins();
            Log.Write("console: Works' test commands " + (Commands.TestCommandsOn ? "on (a test run, UNDERRAILWORKS_TEST=1)" : "off (not a test run)"));
            var run = typeof(bdg).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).First(m => m.Name == "c" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string));
            harmony.Patch(run, prefix: new HarmonyLib.HarmonyMethod(typeof(CommandHooks).GetMethod("Line", BindingFlags.Static | BindingFlags.NonPublic)));
        }
    }
}
