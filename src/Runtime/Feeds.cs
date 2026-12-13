// UnderRailWorks: the game's text feeds (the log at the bottom left: Combat and Chat), line by line.
//   Notify.FeedLineAdded.Add(this, e => { if (e.Line.In("Combat")) Keep(e.Line.Text); });
//   Notify.AddFeedLine(line);     // a line (its rows of coloured runs) in this game's feeds, as the game shows its own
// The game's side: every line reaches the feeds through a96.a(b2h) (the feed service, aha): the feeds it goes to
// (b2h.b(), "Combat" / "Chat"), its rich text (se(): rows of coloured runs) and whether it starts a new block (a()).
// Lines about things the player can't see were already left out (a96.cr).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // A run of text in one colour, part of a line in the game's feeds.
    public struct FeedRun
    {
        // Its text.
        public string Text;
        // Its colour.
        public Color Color;
        // A run of this text in this colour.
        public FeedRun(string text, Color color) { Text = text; Color = color; }
    }

    // One line of a feed: its rows (as the game wrapped them before its own wrapping), each a list of coloured runs.
    public sealed class FeedLine
    {
        // The feeds it goes to ("Combat", "Chat").
        public string[] Feeds = new string[0];
        // It starts a new block in the feed (the game's own flag on the line).
        public bool NewBlock;
        // Its rows, each a list of coloured runs.
        public List<List<FeedRun>> Rows = new List<List<FeedRun>>();
        // It goes to that feed (name ignoring case, e.g. "Combat").
        public bool In(string feed) { return Feeds.Any(f => string.Equals(f, feed, StringComparison.OrdinalIgnoreCase)); }
        // Its plain text: each row's runs joined, rows joined with a space.
        public string Text { get { return string.Join(" ", Rows.Select(r => string.Concat(r.Select(x => x.Text).ToArray())).ToArray()); } }
    }

    // Arguments of Notify.FeedLineAdded: the line that went into the game's feeds.
    public sealed class FeedLineAdd
    {
        internal FeedLineAdd() { }
        // The line as the game added it: its feeds, rows of coloured text.
        public FeedLine Line { get; internal set; }
    }

    public static partial class Notify
    {
        // A line went into the game's feeds (Combat, Chat): FeedLineAdd.Line. Not raised for lines added with
        // Notify.AddFeedLine.
        public static readonly Hook<Action<FeedLineAdd>> FeedLineAdded = new Hook<Action<FeedLineAdd>>("Notify.FeedLineAdded");

        // A line into this game's feeds, shown as the game shows its own (its font, wrapping, the feed tabs). False:
        // no line, or no feeds to add it to.
        public static bool AddFeedLine(FeedLine line)
        {
            if (line == null) return false;
            var feeds = bpo.GetService<aha>() as a96;
            if (feeds == null || FeedHooks.Add == null) return false;
            var rows = new List<dl6>();
            foreach (var r in line.Rows)
                rows.Add(new dl6(r.Select(x => (bph)FeedHooks.RunCtor.Invoke(new object[] { FeedHooks.PenCtor.Invoke(new object[] { feeds.v8(), x.Color }), x.Text, null }))));
            FeedHooks.Adding = true;
            try { FeedHooks.Add.Invoke(feeds, new object[] { new FeedHooks.Given(line.Feeds.ToList(), line.NewBlock, new ecs(rows)) }); }
            finally { FeedHooks.Adding = false; }
            return true;
        }
    }
}

namespace UnderRailWorks.Internal
{
    static class FeedHooks
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        internal static readonly MethodInfo Add = typeof(a96).GetMethod("a", Any, null, new[] { typeof(b2h) }, null);
        internal static readonly ConstructorInfo PenCtor = typeof(d22).GetConstructors().First(c => c.GetParameters().Length == 2);
        internal static readonly ConstructorInfo RunCtor = typeof(bph).GetConstructors().First(c => c.GetParameters().Length == 3 && c.GetParameters()[0].ParameterType == typeof(d22));     // (pen, text, link = null)
        static readonly FieldInfo Rows = typeof(ecs).GetField("a", Any), Runs = typeof(dl6).GetField("a", Any), Pen = typeof(bph).GetField("a", Any), RunText = typeof(bph).GetField("b", Any), PenColor = typeof(d22).GetField("b", Any);
        [ThreadStatic] internal static bool Adding;

        // A line made by Notify.AddFeedLine.
        internal sealed class Given : b2h
        {
            readonly List<string> feeds; readonly bool block; readonly ecs text;
            internal Given(List<string> f, bool b, ecs t) { feeds = f; block = b; text = t; }
            public bool a() { return block; }
            public List<string> b() { return feeds; }
            public ecs se() { return text; }
        }

        static void Adding_(b2h __0)
        {
            if (Adding || !Notify.FeedLineAdded.Any || __0 == null) return;
            try
            {
                var feeds = __0.b();
                if (feeds == null || feeds.Count == 0) return;
                var rich = __0.se();     // a new one each call: the game's own call restyles its copy
                var rows = rich == null ? null : Rows.GetValue(rich) as List<dl6>;
                if (rows == null || rows.Count == 0) return;
                var line = new FeedLine { Feeds = feeds.Where(f => f != null).ToArray(), NewBlock = __0.a() };
                foreach (var row in rows)
                {
                    var runs = Runs.GetValue(row) as List<bph>;
                    var r = new List<FeedRun>();
                    if (runs != null) foreach (var run in runs) { var pen = Pen.GetValue(run); r.Add(new FeedRun((string)RunText.GetValue(run), pen == null ? Color.White : (Color)PenColor.GetValue(pen))); }
                    line.Rows.Add(r);
                }
                var e = new FeedLineAdd { Line = line }; Notify.FeedLineAdded.Run(h => h(e));
            }
            catch (Exception ex) { Log.Warn("feeds: " + ex.Message); }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if (Add == null) { Log.Write("feeds: the feed service's add wasn't found: no feed lines"); return; }
            harmony.Patch(Add, prefix: new HarmonyLib.HarmonyMethod(typeof(FeedHooks).GetMethod("Adding_", BindingFlags.Static | BindingFlags.NonPublic)));
        }
    }
}
