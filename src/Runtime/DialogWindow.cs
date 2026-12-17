// UnderRailWorks: the conversation window as it shows: each line shown (Dialogs.LineShown), its answers' texts
// (Dialogs.AnswerText, Dialogs.RefreshAnswers), whether one is up (Dialogs.IsShown) and closing it (Dialogs.CloseShown),
// and coloured text inside the game's rich text (Text.Colored).
//   Dialogs.LineShown.Add(this, line => Keep(line.Speaker, line.Text));
//   Dialogs.AnswerText.Add(this, e => { if (e.Index == 0) e.Text += " " + Text.Colored("[Mira]", Color.Pink); });
// The game's side: the dialog controller zq (dka.aky()), its runtime epf (zq.nw(); at7() the node: b() text, d()
// choices aof with Text and Answer.d() = disabled), zq.nx() the text shown, zq.nt() the speaker, the window d49
// (zq.h()), its answer rows ejl, the rich text cm3.a.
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
    // A line of a conversation (Dialogs.LineShown): who speaks, the text and the answers.
    public sealed class TalkLine
    {
        // Who holds the conversation: the character that started it (usually the player).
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
        // Its dialog options, in the order shown. Empty: the line only goes on (Continue, or End when it's the last).
        public IList<TalkOption> Options { get; internal set; }
    }

    // Arguments of Dialogs.AnswerText: one answer row of the player's conversation window and the text it shows.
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

    public static partial class Dialogs
    {
        // The open conversation window's answers built again (Dialogs.AnswerText asked again). False: no window open.
        public static bool RefreshAnswers() { return TalkHooks.Refresh(); }
        // Ends whatever conversation the game's window shows now (any: the player's own, a mod's). False: none open.
        public static bool CloseShown() { var c = TalkHooks.ShownController; if (c == null) return false; c.ad(); return true; }
        // A conversation has shown a line and isn't closed (any: the player's own, a mod's). Asks the game's window, so
        // it is right also when one conversation closes as the next opens.
        public static bool IsShown { get { return TalkHooks.ShownController != null; } }
        // The player's own conversation window: each answer's text as shown (AnswerLabel.Index from 0; AnswerLabel.Text,
        // settable), changed by every handler in turn, e.g. a mark after an answer others would pick. The answer itself
        // and what TalkLine reports are unchanged. RefreshAnswers() shows changed marks at once. Every answer row the
        // window builds goes through these handlers; the game's own "Continue." row doesn't.
        public static readonly Hook<Action<AnswerLabel>> AnswerText = new Hook<Action<AnswerLabel>>("Dialogs.AnswerText");
    }

    public static partial class Text
    {
        // Text in a colour of its own inside the game's rich text (conversation lines and answers: Dialogs.AnswerText
        // marks, a mod's dialog lines), e.g. a player's name in their colour. The game's own markup has none ("::"
        // narration, "*" bold); Works splits the marked part into its own run.
        public static string Colored(string text, Microsoft.Xna.Framework.Color color) { return "\u0002" + color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2") + (text ?? "") + "\u0003"; }
    }
}

namespace UnderRailWorks.Internal
{
    static class TalkHooks
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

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

        // zq.nz: a conversation's line shown (any conversation).
        static void Shown(zq __instance)
        {
            if (__instance == opening)
            {
                // Its first line, while it opens: held until the game says whether a window opens at all (Opened).
                try { openingLine = Dialogs.LineShown.Any ? LineOf(__instance) : null; }
                catch (Exception ex) { Log.Warn("talk: conversation line: " + ex.Message); }
                return;
            }
            shownBy = __instance;
            if (!Dialogs.LineShown.Any) return;
            try { var line = LineOf(__instance); if (line != null) Dialogs.LineShown.Run(h => h(line)); }
            catch (Exception ex) { Log.Warn("talk: conversation line: " + ex.Message); }
        }

        // zq.n1: a conversation opening. Its first line is made inside (b() -> nz) before the game decides whether it
        // shows a window at all: a conversation of one line without answers or a next step (a guard's "If you see any
        // Lurkers, run.") is said over the speaker's head instead (c0s, floating text), n1 answers false and no window
        // opens or closes (no n2). That line is no line shown: LineShown runs for it only once the window opened (after
        // Dialogs.Started), and IsShown stays as it was.
        static zq opening; static TalkLine openingLine;
        static void Opening(zq __instance) { opening = __instance; openingLine = null; }
        static void Opened(zq __instance, bool __result)
        {
            if (opening != __instance) return;
            var line = openingLine; opening = null; openingLine = null;
            if (!__result) return;
            shownBy = __instance;
            if (line == null || !Dialogs.LineShown.Any) return;
            try { Dialogs.LineShown.Run(h => h(line)); }
            catch (Exception ex) { Log.Warn("talk: conversation line: " + ex.Message); }
        }

        // zq.n2: the conversation closed (its window gone).
        static void Closed(zq __instance) { if (shownBy == __instance) shownBy = null; }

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
            var hook = Dialogs.AnswerText;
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

        // cm3.a(size, text, ...): the game's rich text, a line per row, runs of (font, colour). A run with Text.Colored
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
            var close = typeof(zq).GetMethod("n2", Any, null, new[] { typeof(el5) }, null);
            harmony.Patch(close, postfix: m("Closed"));
            harmony.Patch(typeof(zq).GetMethod("nz", Any, null, Type.EmptyTypes, null), postfix: m("Shown"));
            // After Saves' Dialogs.Started postfix on the same method (a lower priority runs later).
            var opened = m("Opened"); opened.priority = HarmonyLib.Priority.Low;
            harmony.Patch(typeof(zq).GetMethod("n1", Any, null, new[] { typeof(e89) }, null), prefix: m("Opening"), postfix: opened);
            var row = typeof(ejl).GetConstructor(Any, null, new[] { typeof(int), typeof(string), typeof(int), typeof(bool), typeof(object) }, null);
            if (row != null) harmony.Patch(row, prefix: m("AnswerRow")); else Log.Write("talk: the answer row's constructor wasn't found: no answer marks");
            var rich = typeof(cm3).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault(x => x.Name == "a" && x.ReturnType == typeof(ecs) && x.GetParameters().Length == 6 && x.GetParameters()[1].ParameterType == typeof(string));
            if (rich != null) harmony.Patch(rich, postfix: m("RichText")); else Log.Write("talk: the rich text builder wasn't found: no coloured text");
            Log.Write("talk: hooks in place");
        }
    }
}
