// UnderRailWorks example: an API mod. Works has Text.Set (replace a text for good), but nothing to change the game's
// text as it is looked up. This mod adds that with one Harmony patch and offers it to other mods as a hook, so they get
// what Works' own hooks give (their handlers owned, ordered, removed when they unload, a failing one switched off) and
// only this mod touches the game's code. examples/GameTextUser uses it without referencing this DLL.
//
// The API mod's rules (docs/ModdingGuide.md, "Making an API mod"):
// - its own namespace and id, never UnderRailWorks';
// - the API in one public class, with .NET and Works types only, so other mods can describe it in an interface of
//   their own; only added to within a major version (mod.json "version"; dependents require "GameText >= 1.0");
// - every game lookup checked: if the game changed, the feature is off with one log line, and the dependents carry on.
using System;
using HarmonyLib;
using UnderRailWorks;

namespace GameTextExample
{
    public sealed class GameTextMod : WorksMod
    {
        internal static GameTextApi Api;

        public override void Load()
        {
            Api = new GameTextApi(this);
            Mods.Provide(this, Api);
            // The game's text lookup ("category/key" -> the text in the player's language), by its stable name (GameCode,
            // as examples/StableNames): T07962.M1, string(string). Never by its scrambled name, which a game update changes.
            var lookup = GameCode.Method("T07962", "M1") as System.Reflection.MethodInfo;
            if (lookup == null || lookup.ReturnType != typeof(string)) { Log.Info("the game's text lookup wasn't found: Shown is off"); return; }
            new Harmony("GameText").Patch(lookup, postfix: new HarmonyMethod(typeof(GameTextMod), nameof(Looked)));
            Api.Working = true;
            Log.Info("ready");
        }

        static void Looked(string __0, ref string __result)
        {
            var api = Api;
            if (api == null || !api.Shown.Any || __0 == null) return;
            // One argument object per lookup (Works' HookValue: the key, and the text each handler may change), so
            // dependents need no reference to this DLL and the hook keeps Works' hook rules.
            var e = new HookValue<string>(__0, __result);
            api.Shown.Run(api.Mod, h => h(e));
            if (e.Value != null) __result = e.Value;
        }
    }

    // What other mods see (Mods.Api<T>("GameText")).
    public sealed class GameTextApi
    {
        internal readonly WorksMod Mod;
        internal GameTextApi(WorksMod mod) { Mod = mod; Shown = new Hook<Action<HookValue<string>>>(mod, "GameText.Shown"); }

        // Every lookup of the game's text: Key is the text's key ("category/key"), Value the text to show; set Value to
        // change it (null: the text stays as it was). Handlers run in load order, each seeing the Value the one before
        // set: the last has the final say.
        public Hook<Action<HookValue<string>>> Shown { get; private set; }
        // False when the game's lookup wasn't found (a game update): Shown then never runs.
        public bool Working { get; internal set; }
    }
}
