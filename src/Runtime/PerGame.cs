// UnderRailWorks: state Works keeps about one game (characters, their entities, colours by character...) that must
// not outlive it. Each such collection is registered where it is made (PerGame.Track), and all are cleared together
// when a new game starts, a save is loaded (World.ForgetAll) and on the main menu (REPORT.md 9.2: controlled
// characters and party colours once survived loads and new games, holding dead zones' objects). Registering at the
// field keeps a new one from being forgotten.
using System;
using System.Collections;
using System.Collections.Generic;

namespace UnderRailWorks.Internal
{
    static class PerGame
    {
        static readonly List<KeyValuePair<string, Action>> resets = new List<KeyValuePair<string, Action>>();

        // A collection (a dictionary, set or list) cleared at each new game, load and main menu, under its own lock.
        internal static T Track<T>(T collection, string what) where T : class
        {
            Action clear;
            var dict = collection as IDictionary;
            var list = collection as IList;
            if (dict != null) clear = () => { lock (collection) dict.Clear(); };
            else if (list != null) clear = () => { lock (collection) list.Clear(); };
            else
            {
                var m = collection.GetType().GetMethod("Clear", Type.EmptyTypes);
                if (m == null) throw new ArgumentException("PerGame.Track: " + what + " has no Clear()");
                clear = () => { lock (collection) m.Invoke(collection, null); };
            }
            Register(what, clear);
            return collection;
        }
        // Any other reset.
        internal static void Register(string what, Action reset) { lock (resets) resets.Add(new KeyValuePair<string, Action>(what, reset)); }

        // Every registered reset (each on its own: one failing doesn't stop the others).
        internal static void Reset(string why)
        {
            List<KeyValuePair<string, Action>> all;
            lock (resets) all = new List<KeyValuePair<string, Action>>(resets);
            foreach (var r in all)
                try { r.Value(); } catch (Exception ex) { Log.Warn("per-game state: " + r.Key + " (" + why + "): " + ex.Message); }
        }
    }
}
