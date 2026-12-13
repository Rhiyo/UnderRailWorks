// UnderRailWorks: the one event model every area of the API uses (as tModLoader's hooks, adapted):
// - Hook<T>: every handler runs, in mod load order (requirements first), e.g. "a layer is about to be drawn".
// - ReplaceHook<T> (and "first answer" hooks, RunUntil): handlers are asked from the last in load order back to the
//   first until one returns true: that one has taken the step, and the game's own step and the rest are skipped
//   (e.g. "draw this layer yourself"; one replacement, never two drawings).
// One rule for players and mod authors: the mod lower in the load order (the main menu's Mods screen, top to bottom) has the final
// say. With Hook<T> that's because it runs last (a value it sets stays); with ReplaceHook<T> because it's asked first.
// HookOrder moves a handler within that: Last = the final say, First = the first to run / the last to be asked.
// A handler that throws is logged with its mod's name and keeps running; one that fails 10 times in a row (a run
// without an error starts the count again) is switched off for the rest of the session, and the player is told (the
// mod's card on the Mods screen, the main menu's problem notice, or a message in the game's log while playing). The
// first 3 failures of a handler are logged in full, then a count per minute. The game and the other mods carry on
// (tModLoader lets such an exception through). With no handlers, the game runs as stock.
// Mods make hooks too (an API mod offering its own events: new Hook<T>(this, "MyLib.Something")): the same ownership,
// order and failure handling for the handlers other mods add. Only the mod that made a hook runs it (Run(this, ...)),
// and its hooks go with its code when it is unloaded or reloaded (dependents add their handlers again on Mods.Reloaded).
using System;
using System.Collections.Generic;
using System.Linq;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// Where a handler runs among a hook's handlers; handlers of the same order keep the load order. In a Hook, First runs
// first and Last runs last (the final say: a value it sets stays). In a ReplaceHook or a "first answer" hook it is the
// other way round: Last is asked first (the final say again), First is asked last. The numbers are the sort key and
// are 1000 apart, so a level between two (or before First, below 0) can be added later without moving these.
public enum HookOrder { First = 0, Early = 1000, Normal = 2000, Late = 3000, Last = 4000 }

// The base of Hook and ReplaceHook: adding and removing a mod's handlers, in an order. Hooks run on the game's thread
// (add and remove handlers there too). A run goes over the handlers as they were when it started: one added or removed
// by a handler takes effect at the next run. A handler that throws is reported as its mod's error and the rest still
// run; one that fails 10 times in a row (a run without an error starts the count again) is switched off until the
// game restarts or its mod is reloaded, and the player is told (the Mods screen, the main menu's notice, the game's
// log). A mod's handlers go when it is reloaded or switched off.
public abstract class HookBase<T> : IModOwned, HookOwner where T : class
{
    void HookOwner.SetOnFailure(Action<string> onFailure) { OnFailure = onFailure; }
    readonly string name;
    internal T[] handlers = new T[0];
    string[] owners = new string[0];
    int[] orders = new int[0];
    readonly Dictionary<T, int> failures = new Dictionary<T, int>();
    // Each handlers array's owners: a run keeps its snapshot even when a handler adds or removes one meanwhile, and
    // still knows whose each handler is (its interface, its errors).
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<T[], string[]> ownersOf = new System.Runtime.CompilerServices.ConditionalWeakTable<T[], string[]>();
    void Set(T[] h, string[] o, int[] r)
    {
        // An empty array may be the runtime's shared one (Array.Empty): it has no owners to look up anyway.
        if (h.Length > 0) { ownersOf.Remove(h); ownersOf.Add(h, o); }
        owners = o; orders = r; handlers = h;
    }
    // Failures in a row that switch a handler off; failures logged in full per handler before a count per minute.
    const int MaxFailures = 10, LoggedInFull = 3;
    readonly Dictionary<T, int> totals = new Dictionary<T, int>();     // every failure of a handler (logging)
    int quiet; DateTime quietSince; string quietMod, quietLast;       // failures not logged in full since quietSince
    // The mod that made this hook (null: Works' own).
    readonly string maker;
    internal HookBase(string name) : this(name, null) { }
    internal HookBase(string name, string maker) : this(name, maker, true) { }
    // register false: an instance's hook (a UI widget's) that isn't in Works' list of hooks, so it goes with its
    // object; a reloaded mod's handlers on it aren't taken off (the widget goes with that mod's interface).
    internal HookBase(string name, string maker, bool register) { this.name = name; this.maker = maker; if (register) lock (ModScope.Hooks) ModScope.Hooks.Add(this); }
    static string IdOf(WorksMod mod)
    {
        if (mod == null) throw new ArgumentNullException("mod", "Add(this, handler): the mod adding the handler");
        return mod.Id;
    }
    internal static string MakerId(WorksMod mod)
    {
        if (mod == null) throw new ArgumentNullException("mod", "a mod's hook needs its mod: new Hook<T>(this, name)");
        return mod.Id;
    }
    readonly HashSet<string> refused = new HashSet<string>();
    // Run(mod, ...) by the mod that made the hook; anyone else (or a hook of Works') is refused, logged once per mod.
    internal bool RunBy(WorksMod mod)
    {
        string id = mod == null ? null : mod.Id;
        if (maker != null && id != null && string.Equals(id, maker, StringComparison.OrdinalIgnoreCase)) return true;
        lock (refused) if (refused.Add(id ?? "?")) Log.Write("mods: " + (id ?? "?") + " can't run the hook " + name + ": only " + (maker ?? "UnderRailWorks") + ", which made it, runs it");
        return false;
    }

    // Reloading a mod: its handlers go (the new code adds its own). A hook it made goes as a whole: its handlers
    // (other mods' too: they ask the new code's API again on Mods.Reloaded) and its place in the list.
    void IModOwned.RemoveOwner(string mod)
    {
        if (maker != null && string.Equals(maker, mod, StringComparison.OrdinalIgnoreCase))
        {
            failures.Clear(); totals.Clear();
            Set(new T[0], new string[0], new int[0]);
            lock (ModScope.Hooks) ModScope.Hooks.Remove(this);
            return;
        }
        var keep = Enumerable.Range(0, handlers.Length).Where(i => owners[i] != mod).ToList();
        if (keep.Count == handlers.Length) return;
        foreach (var i in Enumerable.Range(0, handlers.Length).Where(i => owners[i] == mod)) { failures.Remove(handlers[i]); totals.Remove(handlers[i]); }     // nothing keeps the old code alive
        var h = keep.Select(i => handlers[i]).ToArray(); var o = keep.Select(i => owners[i]).ToArray(); var r = keep.Select(i => orders[i]).ToArray();
        Set(h, o, r);
    }
    // One mod's handlers only (a reloaded mod catching up: GameStarted, ZoneLoaded...; Keybind.Press). Returns how
    // many it has (each was called).
    internal int RunFor(string mod, Action<T> call)
    {
        var list = handlers; var o = owners; int n = 0;
        for (int i = 0; i < list.Length && i < o.Length; i++)
        {
            if (o[i] != mod) continue;
            n++;
            var was = ModScope.Current; ModScope.Current = mod;     // what it adds is its own (removed at its next reload)
            try { call(list[i]); Succeeded(list, i); } catch (Exception ex) { Failed(list, i, ex); }
            finally { ModScope.Current = was; }
        }
        return n;
    }
    // While a handler runs: its mod (what it adds to the interface is its own, removed if the mod is reloaded).
    internal string OwnerAt(T[] list, int i) { string[] o; return list != null && ownersOf.TryGetValue(list, out o) && i < o.Length ? o[i] : null; }

    // True if any mod has a handler on this hook (with none, the game runs as stock and the hook's work is skipped).
    public bool Any { get { return handlers.Length > 0; } }
    internal bool HasOwner(string mod) { return owners.Any(o => string.Equals(o, mod, StringComparison.OrdinalIgnoreCase)); }

    // Adds your mod's handler at HookOrder.Normal: after the handlers of mods earlier in the load order. mod: your mod
    // (the log names it if the handler fails; the handler goes when your mod is reloaded or switched off).
    public void Add(WorksMod mod, T handler) { Add(IdOf(mod), handler, HookOrder.Normal); }
    // order: where among the handlers this one runs (First: runs before the rest in a Hook, and is asked last in a
    // ReplaceHook or RunUntil); handlers of the same order keep the load order.
    public void Add(WorksMod mod, T handler, HookOrder order) { Add(IdOf(mod), handler, order); }
    // mod: the mod's id, for the log if the handler fails.
    internal void Add(string mod, T handler) { Add(mod, handler, HookOrder.Normal); }
    internal void Add(string mod, T handler, HookOrder order)
    {
        // After every handler of an earlier order, and of the same order from a mod earlier in the load order (so a
        // reloaded mod's handlers go back to where they were, not to the end).
        int at = 0, rank = Rank(mod);
        while (at < orders.Length && (orders[at] < (int)order || (orders[at] == (int)order && Rank(owners[at]) <= rank))) at++;
        var h = new List<T>(handlers); h.Insert(at, handler);
        var o = new List<string>(owners); o.Insert(at, mod);
        var r = new List<int>(orders); r.Insert(at, (int)order);
        Set(h.ToArray(), o.ToArray(), r.ToArray());
    }

    // A handler's place by its mod: Works' own (no such mod) before every mod, then mods in load order; a mod being
    // loaded now that has no place yet (switched on in the session, or reloaded after it had failed: LoadIndex -1 until
    // its Load is done) after the others, as it will be (Stacks.Rank does the same).
    static int Rank(string mod) { var m = mod == null ? null : ModLoader.Find(mod); return m == null ? -1 : m.LoadIndex < 0 ? int.MaxValue : m.LoadIndex; }

    // Removes a handler added before (the same delegate; its first place in the list, whichever mod added it).
    // Nothing happens if it isn't there.
    public void Remove(T handler)
    {
        int i = Array.IndexOf(handlers, handler);
        if (i < 0) return;
        var h = new List<T>(handlers); var o = new List<string>(owners); var r = new List<int>(orders);
        h.RemoveAt(i); o.RemoveAt(i); r.RemoveAt(i);
        Set(h.ToArray(), o.ToArray(), r.ToArray());
    }

    // Each handler in turn until call returns true; a throwing handler is removed.
    internal bool Each(Func<T, bool> call)
    {
        var list = handlers;     // a snapshot: handlers may be removed while running
        for (int i = list.Length - 1; i >= 0; i--)     // from the last: the lower mod in the load order has the final say
        {
            long started = Profiler.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            var was = ModScope.Current; ModScope.Current = OwnerAt(list, i);
            try { bool took = call(list[i]); Succeeded(list, i); if (took) return true; }
            catch (Exception ex) { Failed(list, i, ex); }
            finally { ModScope.Current = was; if (started != 0) Profiled(i, started); }
        }
        return false;
    }

    // For hot call sites (every world layer) that loop over the handlers themselves, without a closure per call:
    //   var list = hook.Snapshot; for (...) { long t = hook.Starting(); try { list[i](a); hook.Succeeded(list, i); } catch (Exception ex) { hook.Failed(list, i, ex); } finally { hook.Done(i, t); } }
    internal T[] Snapshot { get { return handlers; } }
    internal long Starting() { return Profiler.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0; }
    internal void Done(int i, long started) { if (started != 0) Profiled(i, started); }
    void Profiled(int i, long started) { var o = owners; Profiler.Add(i < o.Length ? o[i] : "?", name, System.Diagnostics.Stopwatch.GetTimestamp() - started); }

    // Set for hooks where a failed handler can't be left running (drawing: the game's drawing state may be half
    // changed): called with the mod's id instead of counting to MaxFailures.
    internal Action<string> OnFailure;

    // A handler ran without an error: its count of failures in a row starts again.
    internal void Succeeded(T[] list, int i) { if (failures.Count > 0) failures.Remove(list[i]); }

    internal void Failed(T[] list, int i, Exception ex)
    {
        string mod = OwnerAt(list, i) ?? OwnerOf(list[i]);
        var handler = list[i];
        int total; totals.TryGetValue(handler, out total); totals[handler] = ++total;
        bool full = total <= LoggedInFull;
        ModErrors.Report(mod, name, ex, full);     // counted on the mod's card; logged in full only for the first ones
        if (OnFailure != null) { Log.Write("mods: " + mod + ": its " + name + " handler failed: " + ex); OnFailure(mod); return; }
        int n; failures.TryGetValue(handler, out n); failures[handler] = ++n;
        if (n >= MaxFailures)
        {
            Remove(handler); failures.Remove(handler); totals.Remove(handler);
            FlushQuiet();
            Log.Error("mods: " + mod + ": its " + name + " handler failed " + n + " times in a row and was switched off until the game restarts (or the mod is reloaded): " + ex.GetType().Name + ": " + ex.Message);
            ModErrors.SwitchedOff(mod, name, n, ex);
            return;
        }
        if (full) { Log.Write("mods: " + mod + ": its " + name + " handler failed (" + n + " in a row): " + ex); return; }
        // A handler failing again and again (every frame): a count per minute instead of a stack trace each time.
        var now = DateTime.UtcNow;
        if (quiet == 0) quietSince = now;
        quiet++; quietMod = mod; quietLast = ex.GetType().Name + ": " + ex.Message;
        if ((now - quietSince).TotalSeconds >= 60) FlushQuiet();
    }
    void FlushQuiet()
    {
        if (quiet == 0) return;
        Log.Write("mods: " + quietMod + ": its " + name + " handler failed " + quiet + " more time(s) since " + quietSince.ToLocalTime().ToString("HH:mm:ss") + " (last: " + quietLast + ")");
        quiet = 0;
    }
    string OwnerOf(T handler) { var h = handlers; for (int k = 0; k < h.Length; k++) if (h[k] == handler) return owners[k]; return "?"; }
}

// Every handler runs.
public sealed class Hook<T> : HookBase<T> where T : class
{
    internal Hook(string name) : base(name) { }
    // A hook of one object's (a feat's, a config's, a widget's). maker: the id of the mod it belongs to (it goes when
    // that mod is reloaded; null: Works'); register false: not kept in Works' list (see HookBase).
    internal Hook(string name, string maker, bool register) : base(name, maker, register) { }
    // A hook of your mod's, for other mods to handle (an API mod's events). name: for the log ("MyLib.Something").
    // T: Action<A> with one argument object A, as Works' own hooks: HookValue<T> or CancellableHookValue<T> keep
    // dependents free of your DLL, or a class of your own (derived from Cancellable for a veto).
    public Hook(WorksMod mod, string name) : base(name, MakerId(mod)) { }
    // Runs every handler, in order (from your mod only: the one that made the hook; anyone else's call runs nothing and
    // is logged once). call: how to call one, e.g. h => h(value).
    public void Run(WorksMod mod, Action<T> call) { if (RunBy(mod)) Run(call); }
    // Handlers until one returns true, from the last in load order (the lower mod has the final say); true if one did.
    // False too when the caller isn't the mod that made the hook (nothing runs).
    public bool RunUntil(WorksMod mod, Func<T, bool> call) { return RunBy(mod) && Each(call); }
    internal void Run(Action<T> call)
    {
        var list = handlers;
        for (int i = 0; i < list.Length; i++)
        {
            long started = Starting();
            var was = ModScope.Current; ModScope.Current = OwnerAt(list, i);
            try { call(list[i]); Succeeded(list, i); }
            catch (Exception ex) { Failed(list, i, ex); }
            finally { ModScope.Current = was; Done(i, started); }
        }
    }
    // Handlers until one returns true, from the last in load order (for "the final say wins" hooks).
    internal bool RunUntil(Func<T, bool> call) { return Each(call); }
}

// The argument of a hook a mod makes for other mods (an API mod's events), when the event is "this thing, with this
// value; change it if you like": new Hook<Action<HookValue<T>>>(this, "MyLib.Something"). Only Works and .NET types in
// it, so a dependent describes the hook in an interface of its own (Mods.Api<T>) without referencing the API mod's DLL,
// and it keeps to the hook rules every Works hook keeps (one argument object, no returned value to change something).
// The mod running the hook makes one per call, runs the handlers, then reads Value: each handler sees the Value the
// one before left, so the last in load order has the final say. T may be any type (a ValueTuple carries several
// values). For a veto: CancellableHookValue<T>. A mod whose dependents reference its DLL may derive argument classes of
// its own from Cancellable instead.
//   var e = new HookValue<string>(key, text); Shown.Run(this, h => h(e)); text = e.Value;
public sealed class HookValue<T>
{
    // key: what the event is about (a text key, an item code, an id; null is allowed); value: the value to start with.
    public HookValue(string key, T value) { Key = key; Value = value; }
    // What the event is about, as the mod running the hook gave it (fixed: handlers read it).
    public string Key { get; private set; }
    // The value: as the mod running the hook gave it, or as an earlier handler set it. Set it to change what the
    // running mod goes on with (the hook's own description says what that does).
    public T Value { get; set; }
}

// HookValue<T> with a veto, for a hook a mod makes for other mods that can be stopped: a handler calls Cancel() (it
// sticks; CancelledBy names the first mod that did), and the mod running the hook reads Cancelled once all ran.
//   var e = new CancellableHookValue<int>(code, price); Buying.Run(this, h => h(e)); if (e.Cancelled) return;
public sealed class CancellableHookValue<T> : Cancellable
{
    // key: what the event is about (null is allowed); value: the value to start with.
    public CancellableHookValue(string key, T value) { Key = key; Value = value; }
    // What the event is about, as the mod running the hook gave it (fixed: handlers read it).
    public string Key { get; private set; }
    // The value: as the mod running the hook gave it, or as an earlier handler set it.
    public T Value { get; set; }
}

// The first handler that returns true replaces the game's step.
public sealed class ReplaceHook<T> : HookBase<T> where T : class
{
    internal ReplaceHook(string name) : base(name) { }
    // A hook of your mod's where one handler can take the step (returns true) and the rest are skipped.
    public ReplaceHook(WorksMod mod, string name) : base(name, MakerId(mod)) { }
    // Asks the handlers from the last in load order until one returns true. True if a handler took the step (then skip
    // your own). From your mod only, the one that made the hook: anyone else gets false and nothing runs.
    public bool Run(WorksMod mod, Func<T, bool> call) { return RunBy(mod) && Run(call); }
    internal bool Run(Func<T, bool> call) { return Each(call); }
}
}

namespace UnderRailWorks.Internal
{
    interface HookOwner { void SetOnFailure(Action<string> onFailure); }

    // works.perf: time spent in each mod's handlers per hook, while switched on.
    static class Profiler
    {
        internal static bool On;
        static double until, elapsed;
        static readonly Dictionary<string, long[]> totals = new Dictionary<string, long[]>();     // "mod|hook" -> ticks, calls
        internal static void Add(string mod, string hook, long ticks)
        {
            long[] t;
            var key = mod + "|" + hook;
            if (!totals.TryGetValue(key, out t)) totals[key] = t = new long[2];
            t[0] += ticks; t[1]++;
        }
        static long allocStart; static int gc0Start, gc1Start, gc2Start;
        // .NET's GC.GetTotalAllocatedBytes (not in the Mono reference assemblies the build compiles against).
        static readonly System.Reflection.MethodInfo TotalAllocated = typeof(GC).GetMethod("GetTotalAllocatedBytes", new[] { typeof(bool) });
        static long Allocated() { return TotalAllocated == null ? 0 : (long)TotalAllocated.Invoke(null, new object[] { false }); }
        internal static void Start(double seconds)
        {
            totals.Clear(); elapsed = 0; until = seconds; On = true;
            allocStart = Allocated(); gc0Start = GC.CollectionCount(0); gc1Start = GC.CollectionCount(1); gc2Start = GC.CollectionCount(2);
        }
        internal static void Tick(double seconds)
        {
            if (!On) return;
            elapsed += seconds;
            if (elapsed < until) return;
            On = false;
            var freq = (double)System.Diagnostics.Stopwatch.Frequency;
            var rows = totals.OrderByDescending(kv => kv.Value[0]).Take(15).Select(kv =>
                kv.Key.Replace("|", ": ") + "  " + (kv.Value[0] * 1000.0 / freq / Math.Max(0.001, elapsed)).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " ms/s, "
                + kv.Value[1] + " calls").ToList();
            var byMod = totals.GroupBy(kv => kv.Key.Split('|')[0]).Select(g => new { Mod = g.Key, Ms = g.Sum(kv => kv.Value[0]) * 1000.0 / freq / Math.Max(0.001, elapsed) })
                .OrderByDescending(x => x.Ms).Select(x => x.Mod + " " + x.Ms.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " ms/s").ToList();
            Log.Always("perf: " + elapsed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s of game; by mod: " + string.Join(", ", byMod));
            Log.Always("perf: allocated " + ((Allocated() - allocStart) / 1048576.0 / Math.Max(0.001, elapsed)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                + " MB/s (whole process), collections gen0 " + (GC.CollectionCount(0) - gc0Start) + ", gen1 " + (GC.CollectionCount(1) - gc1Start) + ", gen2 " + (GC.CollectionCount(2) - gc2Start));
            foreach (var r in rows) Log.Always("perf:   " + r);
            Commands.Print("works.perf: " + string.Join("; ", byMod));
        }
    }
}
