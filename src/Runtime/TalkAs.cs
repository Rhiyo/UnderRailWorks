// UnderRailWorks: a conversation held by a character other than the player (a co-op partner, a second protagonist)
// that someone else follows and answers (over the network, a mod's own window...).
//   TalkAs.Talk(buddy, npc, line => Show(line.Speaker, line.Text, line.Options), () => Hide());
//   TalkAs.Choose(2);      // the answer the remote player picked (-1: Continue / End when there are none)
// The character walks to the NPC and starts the conversation as the player's click does (its own j7.a), the game runs
// it as usual (scripts, quests, items, XP all happen in this game), but:
// - the character's own sheet answers the dialog's checks (skills, items, stats: the game reads them from "the
//   player", cyt.v(), which is swapped to its sheet while the dialog is evaluated, synchronously, and back);
// - the dialog window stays hidden on this machine, and this game isn't paused for it (the counters zq.n1 raises,
//   dka.aml/amf/amh, are lowered again and raised before zq.n2 lowers them);
// - only one conversation at a time, as in the game (the player can't start one meanwhile).
// Needs a character with a whole player sheet (World.SpawnFromCharacterFile). The game's side: the dialog controller
// zq (dka.aky()), its runtime epf (zq.nw(); at7() the node: b() text, d() choices aof with Text and Answer.d() =
// disabled), zq.nx() the text shown, zq.nt() the speaker, the window d49 (zq.h()), d49.a(int, ecs) answers.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // One dialog option of a TalkLine (an answer, as DialogLine.Option adds them): its index, text and whether it can be
    // chosen.
    public sealed class TalkOption
    {
        // Its place among the line's answers.
        public int Index { get; internal set; }
        // The answer's text.
        public string Text { get; internal set; }
        // It can be chosen now.
        public bool Enabled { get; internal set; }
    }
    // A line of a conversation (Dialogs.LineShown, TalkAs): who speaks, the text and the answers.
    public sealed class TalkLine
    {
        // Who holds the conversation (the player, or TalkAs's speaker).
        public Character Talker { get; internal set; }
        // The speaker's name as the game shows it ("" when the line has no speaker).
        public string Speaker { get; internal set; }
        // The character speaking the line (its entity in the world), or null (narration, a speaker not in the area).
        public Character SpeakerCharacter { get; internal set; }
        // The line's text as the game shows it (tokens filled in), or RawText when the game has none ready.
        public string Text { get; internal set; }
        // The line as the dialog has it, before the game made it ready to show (its tokens, its markup): to show it in
        // another game's window, which makes it ready the same way.
        public string RawText { get; internal set; }
        // Its dialog options, in the order shown. Empty: the line only goes on (Choose(-1): Continue, or End when it's
        // the last).
        public IList<TalkOption> Options { get; internal set; }
    }

    // Arguments of TalkAs.AnswerText: one answer row of the player's conversation window and the text it shows.
    public sealed class AnswerLabel
    {
        internal AnswerLabel() { }
        // The answer's index among the line's answers, from 0.
        public int Index { get; internal set; }
        // The text shown: as the dialog has it, then as the handlers before this one left it. Set it to change the row
        // (null leaves it as it was).
        public string Text { get { return text; } set { if (value != null) text = value; } }
        string text;
    }

    // A conversation held by a character other than the player (a co-op partner), followed and answered from elsewhere.
    public static class TalkAs
    {
        // The speaker walks to the NPC (when more than 2.5 tiles away) and holds the conversation; onLine gets every
        // line, onEnd runs once it's over, also when the game refuses it (combat, another conversation) or the walk
        // gives up (after 30 s, a death, or it stopped short). False: no such characters, the speaker has no player
        // sheet, either can't converse (no dialog aspect), a TalkAs conversation is already going (IsOpen), or no free
        // tile near the NPC to walk to (or the walk was refused).
        public static bool Talk(Character speaker, Character npc, Action<TalkLine> onLine, Action onEnd) { return Talk(speaker, npc, onLine, onEnd, false); }
        // pause: the game pauses while it runs, as for the player's own conversations (else it goes on).
        public static bool Talk(Character speaker, Character npc, Action<TalkLine> onLine, Action onEnd, bool pause)
        {
            var me = speaker == null ? null : speaker.Entity as c5x;
            var them = npc == null ? null : npc.Entity as c5x;
            var sheet = me == null || me.GetAspect<amc>() == null ? null : me.GetAspect<amc>().aa() as au2;
            var mine = me == null ? null : me.GetAspect<j7>(); var theirs = them == null ? null : them.GetAspect<j7>();
            if (sheet == null || mine == null || theirs == null || IsOpen) return false;
            var run = new TalkHooks.Run { Speaker = me, Sheet = sheet, OnLine = onLine, OnEnd = onEnd, Npc = npc, Who = speaker, Mine = mine, Theirs = theirs, KeepPaused = pause };
            // Walks next to the NPC first (its ordinary walk order), then the conversation starts without the game's own
            // approach step (which didn't move a character a mod controls).
            var at = npc.Position;
            if (Math.Abs(speaker.Position.X - at.X) + Math.Abs(speaker.Position.Y - at.Y) > 2.5f)
            {
                var spot = World.FreeTilesNear((int)Math.Round(at.X), (int)Math.Round(at.Y), 2).OrderBy(t => Math.Abs(t.X - at.X) + Math.Abs(t.Y - at.Y)).ThenBy(t => Math.Abs(t.X - speaker.Position.X) + Math.Abs(t.Y - speaker.Position.Y)).FirstOrDefault();
                if (spot == Microsoft.Xna.Framework.Point.Zero || !speaker.WalkTo(spot.X, spot.Y)) return false;
                TalkHooks.Walking = run; run.Waited = 0;
                return true;
            }
            TalkHooks.Start(run);
            return true;
        }
        // A TalkAs conversation is under way: its speaker walking to the NPC, starting, or talking.
        public static bool IsOpen { get { return TalkHooks.Active != null || TalkHooks.Walking != null || TalkHooks.Pending != null; } }
        // Answers with choice index (as listed in the last line), or -1 to go on / end when it has none. False: no
        // TalkAs conversation talking now, no such answer, or a disabled one.
        public static bool Choose(int index) { return TalkHooks.Choose(index); }
        // Ends the TalkAs conversation now (not one whose speaker is still walking to the NPC).
        public static void Close() { var a = TalkHooks.Active; if (a != null && a.Controller != null) a.Controller.ad(); }
        // Ends whatever conversation the game's window shows now (any: the player's own, a mod's). False: none open.
        public static bool CloseShown() { var c = TalkHooks.ShownController; if (c == null) return false; c.ad(); return true; }
        // Text in a colour of its own inside the game's rich text (conversation lines and answers: TalkAs.AnswerText
        // marks, a mod's dialog lines), e.g. a player's name in their colour. The game's own markup has none ("::"
        // narration, "*" bold); Works splits the marked part into its own run.
        public static string Colored(string text, Microsoft.Xna.Framework.Color color) { return "\u0002" + color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2") + (text ?? "") + "\u0003"; }

        // A conversation has shown a line and isn't closed (any: the player's own, or a TalkAs one, whose window is
        // hidden).
        public static bool IsShown { get { return TalkHooks.ShownController != null; } }

        // The player's own conversation window: each answer's text as shown (AnswerLabel.Index from 0; AnswerLabel.Text,
        // settable), changed by every handler in turn, e.g. a mark after an answer others would pick. The answer itself
        // and what TalkLine reports are unchanged. RefreshAnswers() shows changed marks at once. Every answer row the
        // window builds goes through these handlers; the game's own "Continue." row doesn't.
        public static readonly Hook<Action<AnswerLabel>> AnswerText = new Hook<Action<AnswerLabel>>("TalkAs.AnswerText");
        // The open conversation window's answers built again (AnswerText asked again). False: no window open.
        public static bool RefreshAnswers() { return TalkHooks.Refresh(); }
    }
}

namespace UnderRailWorks.Internal
{
    static class TalkHooks
    {
        internal sealed class Run { public c5x Speaker; public au2 Sheet; public Action<TalkLine> OnLine; public Action OnEnd; public zq Controller; public bool Paused; public au2 Saved; public Character Npc, Who; public j7 Mine, Theirs; public double Waited; public bool KeepPaused; }
        internal static Run Pending, Active, Walking;

        internal static void Start(Run r)
        {
            Pending = r;
            r.Mine.a(r.Theirs, false, null, true);
            // Refused (the player is in combat, another conversation...): nothing opened.
            if (Pending == r) { Pending = null; End(r); }
        }

        // Each update: a speaker walking to its NPC starts talking once it's there and stopped (or gives up after 30 s).
        internal static void Tick(double seconds)
        {
            var w = Walking;
            if (w == null) return;
            w.Waited += seconds;
            var a = w.Who.Position; var b = w.Npc.Position;
            bool near = Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) <= 2.5f;
            if (near && !w.Who.IsWalking) { Walking = null; Start(w); }
            else if (w.Waited > 30 || w.Who.IsDead || w.Npc.IsDead || w.Who.Area == null || (!w.Who.IsWalking && !Character.Walks.ContainsKey(w.Who) && w.Waited > 2)) { Walking = null; End(w); }
        }
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        static readonly MethodInfo Answer = typeof(d49).GetMethod("a", Any, null, new[] { typeof(int), typeof(ecs) }, null);
        static readonly MethodInfo Show = typeof(zq).BaseType.GetMethod("b", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(bool) }, null);
        static readonly FieldInfo Model = typeof(zq).GetField("m_a", Any) ?? typeof(zq).GetFields(Any).FirstOrDefault(f => f.FieldType == typeof(azm));

        static dka Game { get { return bpo.GetService<ps>() as dka; } }
        static void SwapIn(Run r) { var s = bpo.GetService<cnk>().aqu(); r.Saved = s.v(); s.a(r.Sheet); }
        static void SwapOut(Run r) { if (r.Saved != null) { bpo.GetService<cnk>().aqu().a(r.Saved); r.Saved = null; } }

        static void Opening(zq __instance, e89 __0)
        { try {
            var p = Pending;
            if (p == null || __0 == null || __0.h() != p.Speaker) return;
            Pending = null; Active = p; p.Controller = __instance;
            SwapIn(p);
        } catch (Exception ex_) { PatchGuard.Failed("TalkAs.Opening", ex_); }
    }

        static void Opened(zq __instance, bool __result)
        {
            var a = Active;
            if (a == null || a.Controller != __instance || a.Saved == null) return;
            SwapOut(a);
            if (!__result) { Active = null; End(a); return; }     // a one-line bark: over already
            try
            {
                if (Show != null) Show.Invoke(__instance, new object[] { false });     // the controller's own switch (b(bool)): its redraws respect it
                var window = __instance.h();
                if (window != null) window.Visible = false;
                var game = Game;
                var model = Model == null ? null : Model.GetValue(__instance) as azm;
                a.Paused = model != null && model.g();
                if (game != null && !a.KeepPaused) { game.amm(); game.amg(); if (a.Paused) game.ami(); }
            }
            catch (Exception ex) { Log.Warn("talk: " + ex.Message); }
            Report(a);
        }

        internal static bool Choose(int index)
        {
            var a = Active;
            if (a == null || a.Controller == null || Answer == null) return false;
            var node = a.Controller.nw() == null ? null : a.Controller.nw().at7();
            if (node == null) return false;
            var choices = node.d();
            if (index >= 0 && (choices == null || index >= choices.Count || choices[index].Answer.d())) return false;     // a disabled answer
            SwapIn(a);
            // As the window's answer (d49.a(int, ecs)) without its log line: the runtime answers, the controller moves on.
            try { var runtime = a.Controller.nw(); if (index >= 0) runtime.aud(index); else runtime.aue(); a.Controller.nz(); var w = a.Controller.h(); if (w != null) w.Visible = false; }
            catch (Exception ex) { Log.Warn("talk: answer: " + (ex.InnerException ?? ex).Message); }
            finally { SwapOut(a); }
            if (Active == a) Report(a);
            return true;
        }

        static void Report(Run a)
        {
            var line = LineOf(a.Controller);
            if (line == null) return;
            try { if (a.OnLine != null) a.OnLine(line); } catch (Exception ex) { Log.Warn("talk: a line handler failed: " + ex.Message); }
        }

        static readonly FieldInfo Initiator = typeof(zq).GetFields(Any).FirstOrDefault(f => f.Name == "g" && f.FieldType == typeof(b0b));
        internal static TalkLine LineOf(zq controller)
        {
            var node = controller.nw() == null ? null : controller.nw().at7();
            if (node == null) return null;
            var speaker = controller.nt();
            var talker = Initiator == null ? null : Initiator.GetValue(controller) as c5x;
            var line = new TalkLine { Talker = talker == null ? null : Character.Of(talker), Speaker = speaker == null ? "" : speaker.ActorName, Text = controller.nx() ?? node.b(), RawText = node.b(), Options = new List<TalkOption>() };
            var speakerEntity = speaker == null ? null : speaker.ActorEntity as c5x;
            if (speakerEntity != null) line.SpeakerCharacter = Character.Of(speakerEntity);
            var choices = node.d();
            if (choices != null) for (int i = 0; i < choices.Count; i++) line.Options.Add(new TalkOption { Index = i, Text = choices[i].Text, Enabled = !choices[i].Answer.d() });
            return line;
        }

        // zq.nz: a conversation's line shown (any conversation: the player's, or one held through TalkAs).
        static void Shown(zq __instance)
        {
            shownBy = __instance;
            if (!Dialogs.LineShown.Any) return;
            try { var line = LineOf(__instance); if (line != null) Dialogs.LineShown.Run(h => h(line)); }
            catch (Exception ex) { Log.Warn("talk: conversation line: " + ex.Message); }
        }

        // zq.n2 lowers the counters n1 raised: ours were lowered already, so they go back up first.
        static void Closing(zq __instance)
        { try {
            var a = Active;
            if (a == null || a.Controller != __instance) return;
            var game = Game;
            if (game != null && !a.KeepPaused) { game.aml(); game.amf(); if (a.Paused) game.amh(); }
        } catch (Exception ex_) { PatchGuard.Failed("TalkAs.Closing", ex_); }
    }

        static void Closed(zq __instance)
        {
            if (shownBy == __instance) shownBy = null; try {
            var a = Active;
            if (a == null || a.Controller != __instance) return;
            Active = null;
            End(a);
        } catch (Exception ex_) { PatchGuard.Failed("TalkAs.Closed", ex_); }
    }

        static void End(Run a) { try { if (a.OnEnd != null) a.OnEnd(); } catch (Exception ex) { Log.Warn("talk: an end handler failed: " + ex.Message); } }

        // The open window's controller (zq.nz runs for every line shown).
        static zq shownBy;
        internal static zq ShownController { get { return shownBy; } }
        static readonly MethodInfo Rebuild = typeof(d49).GetMethod("a", Any, null, Type.EmptyTypes, null);
        internal static bool Refresh()
        {
            var w = shownBy == null ? null : shownBy.h() as d49;
            if (w == null || Rebuild == null) return false;
            try { Rebuild.Invoke(w, null); return true; } catch (Exception ex) { Log.Warn("talk: refreshing answers: " + ex.Message); return false; }
        }
        // ejl(number, text, ...): one answer row of the conversation window (only d49 makes them). Answers written in
        // the game's meta markup ("::Skip intro:") are answers too; the game's own "::Continue.::" row (a line with no
        // answers) has none behind it and keeps its text.
        static void AnswerRow(int __0, ref string __1)
        {
            var hook = TalkAs.AnswerText;
            if (!hook.Any || __1 == null || __0 < 1 || __1 == "::Continue.::") return;
            var e = new AnswerLabel { Index = __0 - 1, Text = __1 };
            var list = hook.Snapshot;
            for (int i = 0; i < list.Length; i++)
            {
                long t = hook.Starting(); var before = e.Text;
                try { list[i](e); hook.Succeeded(list, i); }
                catch (Exception ex) { e.Text = before; hook.Failed(list, i, ex); }
                finally { hook.Done(i, t); }
            }
            __1 = e.Text;
        }

        // cm3.a(size, text, ...): the game's rich text, a line per row, runs of (font, colour). A run with TalkAs.Colored
        // marks (\u0002RRGGBB ... \u0003) is split, the marked part in its colour (the run's font).
        static void RichText(ecs __result)
        {
            var rows = __result == null ? null : RichRows.GetValue(__result) as List<dl6>;
            if (rows == null) return;
            try
            {
                foreach (var row in rows)
                {
                    var parts = row == null ? null : RowRuns.GetValue(row) as List<bph>;
                    if (parts == null || !parts.Any(r => r != null && r.b != null && r.b.IndexOf('\u0002') >= 0)) continue;
                    var runs = new List<bph>();
                    foreach (var r in parts)
                    {
                        if (r == null || r.b == null || r.b.IndexOf('\u0002') < 0) { runs.Add(r); continue; }
                        var text = r.b; int i = 0;
                        while (i < text.Length)
                        {
                            int start = text.IndexOf('\u0002', i);
                            if (start < 0) { runs.Add(RichRun(r, text.Substring(i), null)); break; }
                            if (start > i) runs.Add(RichRun(r, text.Substring(i, start - i), null));
                            int end = text.IndexOf('\u0003', start);
                            if (end < 0 || end - start < 7) { runs.Add(RichRun(r, text.Substring(start + 1), null)); break; }
                            var hex = text.Substring(start + 1, 6);
                            var color = new Microsoft.Xna.Framework.Color(Convert.ToInt32(hex.Substring(0, 2), 16), Convert.ToInt32(hex.Substring(2, 2), 16), Convert.ToInt32(hex.Substring(4, 2), 16));
                            runs.Add(RichRun(r, text.Substring(start + 7, end - start - 7), color));
                            i = end + 1;
                        }
                    }
                    parts.Clear(); parts.AddRange(runs.Where(x => x != null));
                }
            }
            catch (Exception ex) { Log.Warn("talk: coloured text: " + ex.Message); }
        }
        static readonly FieldInfo RichRows = typeof(ecs).GetField("a", BindingFlags.Instance | BindingFlags.Public), StyleFont = typeof(d22).GetField("a", BindingFlags.Instance | BindingFlags.Public), RowRuns = typeof(dl6).GetField("a", BindingFlags.Instance | BindingFlags.Public);     // also method names
        static bph RichRun(bph like, string text, Microsoft.Xna.Framework.Color? color)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var style = color.HasValue ? new d22((string)StyleFont.GetValue(like.a), color.Value) : like.a;
            return new bph(style, text);
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(TalkHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            var open = typeof(zq).GetMethod("n1", Any, null, new[] { typeof(e89) }, null);
            var close = typeof(zq).GetMethod("n2", Any, null, new[] { typeof(el5) }, null);
            harmony.Patch(open, prefix: m("Opening"), postfix: m("Opened"));
            harmony.Patch(close, prefix: m("Closing"), postfix: m("Closed"));
            harmony.Patch(typeof(zq).GetMethod("nz", Any, null, Type.EmptyTypes, null), postfix: m("Shown"));
            var row = typeof(ejl).GetConstructor(Any, null, new[] { typeof(int), typeof(string), typeof(int), typeof(bool), typeof(object) }, null);
            if (row != null) harmony.Patch(row, prefix: m("AnswerRow")); else Log.Write("talk: the answer row's constructor wasn't found: no answer marks");
            var rich = typeof(cm3).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault(x => x.Name == "a" && x.ReturnType == typeof(ecs) && x.GetParameters().Length == 6 && x.GetParameters()[1].ParameterType == typeof(string));
            if (rich != null) harmony.Patch(rich, postfix: m("RichText")); else Log.Write("talk: the rich text builder wasn't found: no coloured text");
            Log.Write("talk: hooks in place (answer " + (Answer != null) + ", model " + (Model != null) + ")");
        }
    }
}
