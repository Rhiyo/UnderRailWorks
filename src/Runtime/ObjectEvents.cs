// UnderRailWorks: world objects being used (doors, containers, switches and levers, computers, anything usable).
//   World.ObjectUsed.Add(this, e => { if (e.Kind == ObjectKind.Door && e.Character != null) Log.Info(e.Character.Name + " used a door"); });
// The game's side: every usable object has a use aspect (bim; doors cnb, containers c7j, ...), and using it is
// bim.a(user, variant, skipChecks, skipDelay): its checks (bim.ww), then either a timed action queued for the user (the
// object's use duration p, when skipDelay is false) or the use itself (its scripts and the aspect's own mz). Switches
// are the axh aspect beside it.
using System;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // What kind of object a use was on (ObjectUse.Kind).
    public enum ObjectKind
    {
        // Something usable that is none of the others (a computer, a machine, a placed object...).
        Other = 0,
        // A door (ObjectUse.Door).
        Door = 1,
        // A container, a corpse to loot included (ObjectUse.Container).
        Container = 2,
        // An object with a switch: a lever, a button (WorldObject.HasSwitch).
        Switch = 3,
    }

    public static partial class World
    {
        // An object in the world was used: the game ran its use (its checks passed; the use's scripts ran, a door
        // turned, a container opened...). ObjectUse.Character (null: no character), Object, Kind, and Door / Container
        // for those. Raised for the player, party members and NPCs alike. A use the game first queues as a timed action
        // (the object's use duration, for a use that doesn't skip it) is raised when it runs only if the game runs it
        // through the same use method: not measured yet. Measured (fixes.sh, Dec 2 2026): Container.Open raised it
        // (Kind Container), also when a Containers.Opening handler then cancelled the opening: the use ran, what it
        // does was refused inside it. To know what came of a use, use the area's own events (Containers.Opened...).
        public static readonly Hook<Action<ObjectUse>> ObjectUsed = new Hook<Action<ObjectUse>>("World.ObjectUsed");
    }

    // Arguments of World.ObjectUsed: who used what.
    public sealed class ObjectUse
    {
        internal ObjectUse() { }
        // Who used it (null: the game's use had no character).
        public Character Character { get; internal set; }
        // The object.
        public WorldObject Object { get; internal set; }
        // What kind of object it is.
        public ObjectKind Kind { get; internal set; }
        // The door, when Kind is Door; null otherwise.
        public Door Door { get; internal set; }
        // The container, when Kind is Container; null otherwise.
        public Container Container { get; internal set; }
    }
}

namespace UnderRailWorks.Internal
{
    static class ObjectEventHooks
    {
        // bim.a(c5x user, string variant, bool skipChecks, bool skipDelay): true when the use ran or was queued. It ran
        // now unless it was queued: a user, a use duration (p) and no skipDelay.
        static void Used(bim __instance, c5x __0, bool __3, bool __result)
        { try {
            if (!__result || !World.ObjectUsed.Any) return;
            if (!__3 && __0 != null && __instance.p > 0) return;     // queued as a timed action: not used yet
            var entity = __instance.a8() as c5x;
            if (entity == null) return;
            var e = new ObjectUse { Character = __0 == null ? null : Character.Of(__0), Object = new WorldObject(entity) };
            var door = __instance as cnb; var box = __instance as c7j;
            if (door != null) { e.Kind = ObjectKind.Door; e.Door = new Door(entity, door); }
            else if (box != null) { e.Kind = ObjectKind.Container; e.Container = new Container(box); }
            else e.Kind = entity.GetAspect<axh>() != null ? ObjectKind.Switch : ObjectKind.Other;
            World.ObjectUsed.Run(h => h(e));
        } catch (Exception ex_) { PatchGuard.Failed("ObjectEventHooks.Used", ex_); }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            var use = typeof(bim).GetMethods(BindingFlags.Instance | BindingFlags.Public).First(m => m.Name == "a" && m.GetParameters().Length == 4 && m.GetParameters()[0].ParameterType == typeof(c5x));
            harmony.Patch(use, postfix: new HarmonyLib.HarmonyMethod(typeof(ObjectEventHooks).GetMethod("Used", BindingFlags.Static | BindingFlags.NonPublic)));
        }
    }
}
