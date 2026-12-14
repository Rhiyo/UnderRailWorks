// UnderRailWorks: a fight as the game's HUD shows it, read from the game (Combat.View): who fights, in turn order, with
// their AP and MP, whose turn it is, the round. A snapshot to show or send elsewhere (a mod's own turn list, another
// machine: a co-op mod puts it into its copy's HUD itself).
//   var view = Combat.View();  send(view.Fighters.Select(f => key(f.Character) + " " + f.ActionPoints + " " + f.MovementPoints) ...)
// The game's side: the combat manager (crp) keeps the turn order (d4n entries: fighter, AP, MP), the index of whose
// turn it is, its state (azz: a no fight, b running, c starting) and phase (bh3: b someone acting). The HUD reads only
// those: the turn panel (AP, MP, whose turn), the AP bar, the End Turn button.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // One fighter in a CombatView: who it is and its AP and MP.
    public sealed class CombatFighter
    {
        // Who it is.
        public Character Character;
        // Its action points, as the combat panel shows them.
        public int ActionPoints;
        // Its movement points, as the combat panel shows them.
        public int MovementPoints;
    }

    // A fight as the HUD shows it (fighters in turn order, whose turn, the round): what Combat.View returns, a snapshot
    // that doesn't follow the fight.
    public sealed class CombatView
    {
        // A fight is on (false: no fight; Combat.View then leaves Fighters empty and Current -1).
        public bool Active;
        public List<CombatFighter> Fighters = new List<CombatFighter>();     // in turn order
        public int Current = -1;                                             // index in Fighters of whose turn it is
        public int Round;                                                    // Combat.Round
    }

    public static partial class Combat
    {
        static readonly FieldInfo TurnOrder = typeof(crp).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).First(f => f.FieldType == typeof(List<d4n>));
        // The fight as the HUD shows it now (Active false: no fight): a new CombatView each call, read from the game's
        // turn order.
        public static CombatView View()
        {
            var v = new CombatView();
            var m = Manager;
            if (m == null || !m.ahg()) return v;
            v.Active = true;
            v.Round = Combat.Round;
            var cur = m.ahe();
            foreach (var e in (List<d4n>)TurnOrder.GetValue(m))
            {
                var f = Fighter(e);
                var c = f == null ? null : Character.Of(f.a8());
                if (c == null) continue;
                if (e == cur) v.Current = v.Fighters.Count;
                v.Fighters.Add(new CombatFighter { Character = c, ActionPoints = (int)Ap(e), MovementPoints = (int)Mp(e) });
            }
            return v;
        }
    }
}
