// Dev Tools: an UnderRailWorks mod. Shortcuts for testing, each switched on by a launch option (Steam: after %command%
// in the launch options; nothing happens without one):
//   -devtools-quickchar          a new character's creation screen comes filled in: a random valid build (abilities,
//                                skills, feats: every point spent, as the screen's own buttons allow) and a random name
//   -devtools-quickchar accept   ... and accepted at once
// Console: devtools.quickchar fills the creation screen that's open now (another random build).
using System;
using System.Collections.Generic;
using System.Linq;
using UnderRailWorks;

[assembly: System.Reflection.AssemblyVersion("0.0.1")]

public sealed class DevTools : WorksMod
{
    static readonly string[] Names = { "Ash", "Brix", "Cole", "Dara", "Ezra", "Fenn", "Gale", "Hollis", "Ivo", "Juno", "Kade", "Lark",
        "Mace", "Nell", "Orin", "Pike", "Quill", "Rhea", "Sable", "Tamsin", "Ulric", "Vex", "Wren", "Yara", "Zed" };
    readonly Random rnd = new Random();
    bool quickChar, quickAccept;
    double acceptIn = -1;

    public override void Load()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.FindIndex(args, a => a.Equals("-devtools-quickchar", StringComparison.OrdinalIgnoreCase));
        quickChar = i >= 0;
        quickAccept = quickChar && i + 1 < args.Length && args[i + 1].Equals("accept", StringComparison.OrdinalIgnoreCase);
        var on = args.Where(a => a.StartsWith("-devtools-", StringComparison.OrdinalIgnoreCase)).ToList();
        Log.Info(on.Count == 0 ? "no launch options: nothing on (-devtools-quickchar [accept])" : "launch options: " + string.Join(" ", on.ToArray()) + (quickAccept ? " accept" : ""));

        CharacterCreation.Opened.Add(this, e =>
        {
            if (!quickChar) return;
            Fill(e.Screen);
            if (quickAccept) acceptIn = 0.5;     // once the screen is up
        });
        GameEvents.Update.Add(this, e =>
        {
            if (acceptIn < 0 || (acceptIn -= e.Seconds) > 0) return;
            acceptIn = -1;
            var c = CharacterCreation.Current;
            if (c != null) { Log.Info("accepting " + c.Name); c.Accept(); }
        });
        Commands.Add(this, "devtools.quickchar", "devtools.quickchar: fill the open character creation with a random build", a =>
        {
            var c = CharacterCreation.Current;
            if (c == null) return "not in character creation";
            Fill(c); c.Refresh();
            return "filled: " + c.Name;
        });
    }

    T Pick<T>(IList<T> list) { return list[rnd.Next(list.Count)]; }

    void Fill(CharacterCreation c)
    {
        c.Name = Pick(Names);
        // Abilities: a few lowered (points back), then every point spent where the screen allows.
        var abilities = c.AbilityNames.OrderBy(x => rnd.Next()).ToList();
        foreach (var a in abilities.Take(rnd.Next(0, 4))) for (int k = rnd.Next(1, 3); k > 0; k--) c.LowerAbility(a);
        Spend(() => c.AbilityPoints, abilities, c.RaiseAbility);
        // Skills: a handful of favourites, then what's left into whole skills one at a time (each up to the cap).
        var skills = c.SkillNames.OrderBy(x => rnd.Next()).ToList();
        Spend(() => c.SkillPoints, skills.Take(rnd.Next(4, 8)).ToList(), c.RaiseSkill);
        foreach (var s in skills) while (c.SkillPoints > 0 && c.RaiseSkill(s)) { }
        // Feats last: their requirements depend on the abilities and skills.
        for (int guard = 0; c.FeatPoints > 0 && guard < 20; guard++)
        {
            var feats = c.FeatsAvailable;
            if (feats.Count == 0 || !c.TakeFeat(Pick(feats))) break;
        }
        Log.Info("quick character " + c.Name + ": " + string.Join(", ", c.AbilityNames.Select(a => a + " " + c.BaseAbility(a)).ToArray())
            + "; skills " + string.Join(", ", c.SkillNames.Where(s => c.BaseSkill(s) > 0).Select(s => s + " " + c.BaseSkill(s)).ToArray())
            + "; feats " + string.Join(", ", c.Feats.ToArray())
            + (c.AbilityPoints + c.SkillPoints + c.FeatPoints > 0 ? "; left " + c.AbilityPoints + "/" + c.SkillPoints + "/" + c.FeatPoints : ""));
    }

    // Spends points one at a time on random choices from the list, until none are left or none can be raised.
    void Spend(Func<int> left, IList<string> from, Func<string, bool> raise)
    {
        var open = from.ToList();
        while (left() > 0 && open.Count > 0)
        {
            var x = Pick(open);
            if (!raise(x)) open.Remove(x);
        }
    }
}
