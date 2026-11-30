// UnderRailWorks: active abilities from mods (tModLoader's hotkeys, sfall's custom actions). The game's own abilities
// (c3n and friends) are saved in the character and would crash the stock game, so a mod ability is Works' own: an icon
// on the mod's ability bar (a HUD part, so layout mods move it), used with a click or its key. It costs AP in
// turn-based combat (on the player's turn), has a cooldown in turns (kept in the mod's per-save data), and may target
// the character under the mouse (press the key while pointing at it). The mod's handler does the effect with
// Works' APIs (damage, statuses, items...). Low-level: ModAbility.CanUse / UseAs for any user (an NPC's turn, a mod's
// own AI), CooldownLeft settable, OnBar = false with Ui.AbilityIcon to show it somewhere else.
//   var bash = Abilities.Add(this, "bash", "Shield Bash", "Knocks the target back.", "art/bash.png",
//       apCost: 20, cooldown: 3, target: AbilityTarget.Character, key: Keys.G);
//   bash.Available = c => c.HasFeat(feat.Key);
//   bash.Activated.Add(this, u => Combat.Damage(u.Target, 10, "Mechanical", u.User));
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // What a mod ability is used on: the user itself, or a character the player picks.
    public enum AbilityTarget { Self, Character }

    // What ModAbility.Activated passes: the ability, who used it and on whom.
    public sealed class AbilityUse
    { internal AbilityUse() { }
        // The ability used.
        public ModAbility Ability { get; internal set; }
        // Who used it (the player from its bar, its key or Use; any character through UseAs).
        public Character User { get; internal set; }
        // What it was used on: the character picked for a Character ability (null if none was given to UseAs), the
        // user itself for a Self one.
        public Character Target { get; internal set; }
    }

    // An ability a mod added with Abilities.Add: its cost, cooldown, key and when it is available.
    public sealed class ModAbility
    { internal ModAbility() { }
        internal WorksMod Owner;
        // The id of the mod that added it.
        public string Mod { get { return Owner.Id; } }
        // The id the mod gave it in Abilities.Add.
        public string Id { get; internal set; }
        // Its shown name (also its key's name in Controls, and in Use's refusals).
        public string Name { get; internal set; }
        // Its description, as given to Abilities.Add.
        public string Description { get; internal set; }
        // AP it costs in turn-based combat (taken after Activated, never below 0 AP); nothing outside combat.
        public int ApCost { get; set; }
        public int Cooldown { get; set; }          // in turns (5 s of game time out of combat)
        // What it is used on (Self: Activated gets the user as the target).
        public AbilityTarget Target { get; internal set; }
        public int Range { get; set; }                      // tiles, for Character targets (0: any distance)
        // Its keybind (players change it in Controls; the default key from Abilities.Add).
        public Keybind Key { get; internal set; }
        internal string IconFile;
        Texture2D icon;
        // Loaded when first drawn (mods add abilities in Load, before the graphics device exists).
        internal Texture2D Icon { get { if ((icon == null || icon.IsDisposed) && IconFile != null) icon = Assets.Texture(Owner, IconFile); return icon; } }
        // Shown and usable only while true for the user (the player on Works' bar; null: always), e.g.
        // c => c.HasFeat(feat.Key).
        public Func<Character, bool> Available { get; set; }
        // It was used (UseAs, the player's Use, Works' bar and key, Ui.AbilityIcon), after CanUse's checks and before its
        // AP and cooldown are taken: the mod's effect goes here (AbilityUse: the user, and the target, the user itself
        // for Self). Handlers run in load order, each as its mod. One that throws is reported as its mod's error and
        // the use fails ("<Name> failed": no AP, no cooldown); after 10 failures it is removed, as on every hook. The
        // hook belongs to the ability's mod: it goes, with every handler, when that mod is reloaded or switched off.
        public Hook<Action<AbilityUse>> Activated { get { return activated ?? (activated = new Hook<Action<AbilityUse>>(Owner, "ModAbility.Activated (" + Id + ")")); } }
        Hook<Action<AbilityUse>> activated;
        // Replaced by Activated: the same handler there, given (user, target).
        [Obsolete("Moved: ModAbility.Activated (a Hook with AbilityUse)")]
        public event Action<Character, Character> Used
        {
            add { if (value != null) LegacyEvents.Add(legacyUsed, Activated, value, ModErrors.ModOf(value.Method.DeclaringType) ?? Mod, u => value(u.User, u.Target)); }
            remove { LegacyEvents.Remove(legacyUsed, Activated, value); }
        }
        readonly List<KeyValuePair<Delegate, Action<AbilityUse>>> legacyUsed = new List<KeyValuePair<Delegate, Action<AbilityUse>>>();
        // On Works' ability bar for its mod (true, the default). False: off the bar, for a mod that shows it elsewhere
        // (Ui.AbilityIcon); its key still uses it.
        public bool OnBar { get { return onBar; } set { if (onBar != value) { onBar = value; AbilityBars.Dirty = true; } } }
        bool onBar = true;

        // Turns left before it can be used again (0: ready). One cooldown for the ability, whoever used it, kept in the
        // mod's SaveData. Setting it starts the cooldown with that many turns left (at most Cooldown; 0 or less: ready
        // now), e.g. to refund a use or to put it on cooldown from a mod's own effect.
        public double CooldownLeft
        {
            get
            {
                if (Cooldown <= 0) return 0;
                var last = SaveData.Of(Owner).Get<double>(CooldownKey, double.NaN);
                if (double.IsNaN(last)) return 0;
                double left = Cooldown - (GameClock.Turns - last);
                return left > Cooldown || left <= 0 ? 0 : left;     // a clock behind the stamp (another save): ready
            }
            set
            {
                if (value <= 0 || Cooldown <= 0) { SaveData.Of(Owner).Remove(CooldownKey); return; }
                SaveData.Of(Owner).Set(CooldownKey, GameClock.Turns - Cooldown + Math.Min(value, Cooldown));
            }
        }
        string CooldownKey { get { return "works_ability_" + Id; } }

        // Whether user could use it on target now, as UseAs checks: a living user, Available for it, the cooldown run
        // out, for Character a living target in Range, and in turn-based combat the user's turn with ApCost AP.
        // target is ignored for Self.
        public bool CanUse(Character user, Character target = null) { string why; return CanUse(user, target, out why); }
        // The same, with why not (a line for the player, e.g. "Zap: out of range"; null when it can).
        public bool CanUse(Character user, Character target, out string why)
        {
            why = WhyNot(user, target);
            return why == null;
        }
        string WhyNot(Character user, Character target)
        {
            if (user == null || user.IsDead) return user == null ? "no user" : Name + ": " + user.Name + " is dead";
            if (!IsAvailable(user)) return Name + " isn't available";
            if (CooldownLeft > 0) return Name + ": ready in " + Math.Ceiling(CooldownLeft) + " turns";
            if (Target == AbilityTarget.Character)
            {
                if (target == null || target.IsDead) return Name + ": point at a target";
                if (Range > 0) { var a = user.Position; var b = target.Position; if (Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) > Range) return Name + ": out of range"; }
            }
            if (Combat.InCombat)
            {
                var current = Combat.Current;
                if (current == null || current.Entity != user.Entity) return user.IsPlayer ? "not your turn" : Name + ": not " + user.Name + "'s turn";
                if (Combat.ActionPoints(user) < ApCost) return Name + ": not enough action points";
            }
            return null;
        }

        // Uses it as user, any character (an NPC's or a companion's use, a mod's own AI): CanUse's checks, then Activated,
        // then in turn-based combat ApCost AP off the user, and the cooldown started. Returns why not (a line for the
        // player), or null when done. The low-level way; Use (the player's) and Works' bar are built on it.
        public string UseAs(Character user, Character target = null)
        {
            var why = WhyNot(user, target);
            if (why != null) return why;
            bool turnBased = Combat.InCombat, failed = false;
            var hook = activated;
            if (hook != null && hook.Any)
            {
                var use = new AbilityUse { Ability = this, User = user, Target = Target == AbilityTarget.Character ? target : user };
                hook.Run(h => { try { h(use); } catch { failed = true; throw; } });     // (the hook reports it as the handler's mod's)
            }
            if (failed) return Name + " failed";
            if (turnBased && ApCost > 0) Combat.SetActionPoints(user, Math.Max(0, Combat.ActionPoints(user) - ApCost));     // the handler may have spent some itself
            if (Cooldown > 0) SaveData.Of(Owner).Set(CooldownKey, GameClock.Turns);
            return null;
        }

        // Uses it as the player would: UseAs(World.Player, target) (the checks, AP and cooldown included). Returns why
        // not (a line for the player), or null when done.
        public string Use(Character target = null)
        {
            var p = World.Player;
            return p == null ? "no player" : UseAs(p, target);
        }

        internal bool IsAvailable(Character p) { try { return Available == null || Available(p); } catch (Exception ex) { ModErrors.Report(Mod, "ability " + Id, ex); return false; } }
    }

    // Active abilities of mods' own: an icon on the mod's ability bar, used with a click or its key.
    public static class Abilities
    {
        internal static readonly List<ModAbility> All = new List<ModAbility>();
        // icon: a PNG in the mod's folder (40 x 40 looks right); key: its default key (players change it in Controls).
        public static ModAbility Add(WorksMod mod, string id, string name, string description, string icon, int apCost = 0, int cooldown = 0,
            AbilityTarget target = AbilityTarget.Self, Keys key = Keys.None)
        {
            var a = new ModAbility { Owner = mod, Id = id, Name = name, Description = description, ApCost = apCost, Cooldown = cooldown, Target = target,
                IconFile = icon, Key = Keybinds.Add(mod, "ability." + id, name, key) };
            All.Add(a);
            AbilityBars.Dirty = true;
            return a;
        }
        // The abilities mod added, in the order added.
        public static IList<ModAbility> Of(WorksMod mod) { return All.Where(a => a.Owner == mod).ToList(); }
    }

    public static partial class Ui
    {
        // An ability's icon as Works' bar shows it (its picture, AP cost, cooldown, the AP-short shade, its tooltip): a
        // click uses a Self ability for the player as the bar's does (a Character one says to point at the target and press
        // its key); as with its key, a click does nothing while the game has hidden its HUD (the game menu, Options or
        // the character sheet open, or the HUD toggled off), the game is paused, or the ability isn't Available. Place it anywhere (Ui.Add), e.g. for an ability taken off the bar (ModAbility.OnBar = false). size:
        // its square's side (as Ui.Custom takes it; 0: the bar's, Ui.S(44)). Throws ArgumentNullException without ability.
        public static UiElement AbilityIcon(ModAbility ability, int size = 0)
        {
            if (ability == null) throw new ArgumentNullException("ability");
            if (size <= 0) size = S(44);
            UiElement icon = null;
            icon = Custom(size, size, c => AbilityBars.Draw(c, ability, icon), at => AbilityBars.Clicked(ability));
            Tooltip(icon, ability.Name + "\n" + ability.Description + "\n" + (ability.ApCost > 0 ? ability.ApCost + " AP" : "No AP") + (ability.Cooldown > 0 ? ", cooldown " + ability.Cooldown + " turns" : "")
                + (ability.Key.Key != Keys.None ? "\nKey: " + Keybinds.Name(ability.Key.Key) : "") + (ability.Target == AbilityTarget.Character ? "\nPoint at the target and press the key." : "\nClick or press the key."));
            return icon;
        }
    }
}

namespace UnderRailWorks.Internal
{
    // An [Obsolete] C# event kept as a forwarder to the Hook that replaced it: each handler added to the event goes on
    // the hook (wrapped), as the mod whose code it is; -= takes the wrapper off again (by the delegate's equality, as
    // events do). The pairs live on the object that has the event, so nothing outlives it.
    static class LegacyEvents
    {
        internal static void Add<T>(List<KeyValuePair<Delegate, T>> pairs, Hook<T> hook, Delegate old, string mod, T wrapper) where T : class
        {
            lock (pairs) pairs.Add(new KeyValuePair<Delegate, T>(old, wrapper));
            hook.Add(mod, wrapper);
        }
        internal static void Remove<T>(List<KeyValuePair<Delegate, T>> pairs, Hook<T> hook, Delegate old) where T : class
        {
            if (old == null) return;
            T wrapper = null;
            lock (pairs)
            {
                int i = pairs.FindLastIndex(kv => kv.Key.Equals(old));
                if (i < 0) return;
                wrapper = pairs[i].Value; pairs.RemoveAt(i);
            }
            hook.Remove(wrapper);
        }
    }

    static class AbilityBars
    {
        internal static bool Dirty = true;
        static object builtFor;
        static readonly Dictionary<string, UiElement> bars = new Dictionary<string, UiElement>();
        static readonly Color Back = new Color(12, 12, 12, 220), Frame = new Color(181, 92, 0), Grey = new Color(90, 90, 90);
        static int Size { get { return Ui.S(44); } }
        static int Gap { get { return Ui.S(4); } }

        internal static void Tick()
        {
            var root = Hud.Root;
            if (root == null || Abilities.All.Count == 0) { builtFor = null; return; }
            if (Dirty || !ReferenceEquals(builtFor, root.Control)) Build(root);
            var p = World.Player;
            if (p == null) return;
            foreach (var bar in bars)
            {
                var shown = Abilities.All.Where(a => a.Mod == bar.Key && a.OnBar && a.IsAvailable(p)).ToList();
                bar.Value.Visible = shown.Count > 0 && Hud.Visible;
            }
            if (Hud.Hidden || GameClock.Paused) return;     // menus, the character sheet, dialogs, the pause: no abilities
            foreach (var a in Abilities.All)
            {
                if (!a.IsAvailable(p) || !a.Key.Pressed) continue;
                var why = a.Use(a.Target == AbilityTarget.Character ? World.Hovered : null);
                if (why != null) Say(why);
            }
        }

        // A click on an ability's icon (Ui.AbilityIcon; the bar's are those): not while paused or when the ability
        // isn't available to the player.
        internal static void Clicked(ModAbility a)
        {
            var p = World.Player;
            if (p == null || Hud.Hidden || GameClock.Paused || !a.IsAvailable(p)) return;     // as for its key (Tick)
            if (a.Target == AbilityTarget.Character) { Say(a.Name + ": point at a target and press " + Keybinds.Name(a.Key.Key)); return; }
            var why = a.Use();
            if (why != null) Say(why);
        }

        static void Say(string text) { Notify.OverPlayer(text, new Color(230, 160, 60)); }

        static void Build(UiElement root)
        {
            Dirty = false; builtFor = root.Control;
            foreach (var b in bars.Values) Ui.Remove(b);
            bars.Clear();
            int row = 0;
            foreach (var group in Abilities.All.Where(a => a.OnBar).GroupBy(a => a.Owner))
            {
                var list = group.ToList();
                var bar = Ui.Panel(list.Count * (Size + Gap) + Gap, Size + 2 * Gap);
                Ui.Add(bar, Ui.Custom(list.Count * (Size + Gap) + Gap, Size + 2 * Gap, c => { c.Fill(c.Bounds, Back); c.Frame(c.Bounds, Frame); }), 0, 0);
                for (int i = 0; i < list.Count; i++) Ui.Add(bar, Ui.AbilityIcon(list[i], Size), Gap + i * (Size + Gap), Gap);
                bars[group.Key.Id] = bar;
                Hud.AddPart(group.Key, "Abilities", bar, HudAnchor.Bottom, 0, Ui.S(70) + row * (Size + 2 * Gap + Ui.S(4)));
                row++;
            }
        }

        internal static void Draw(UiCanvas c, ModAbility a, UiElement el)
        {
            var b = c.Bounds;
            bool hot = el != null && Ui.IsHot(el);
            c.Fill(b, new Color(30, 30, 30, 230));
            if (a.Icon != null && !a.Icon.IsDisposed) c.DrawTexture(a.Icon, new Rectangle(b.X + 2, b.Y + 2, b.Width - 4, b.Height - 4), Color.White);
            else { var n = a.Name.Length > 3 ? a.Name.Substring(0, 3) : a.Name; c.Text(n, b.X + (b.Width - Ui.TextWidth(n)) / 2, a.ApCost > 0 ? b.Y + 2 : b.Y + (b.Height - Ui.LineHeight) / 2, Color.White); }     // above the AP cost
            double left = a.CooldownLeft;
            bool apShort = Combat.InCombat && World.Player != null && Combat.ActionPoints(World.Player) < a.ApCost;
            if (left > 0 || apShort) c.Fill(b, new Color(0, 0, 0, 150));
            if (left > 0) { var t = Math.Ceiling(left).ToString(); c.Text(t, b.X + (b.Width - Ui.TextWidth(t)) / 2, b.Y + (b.Height - Ui.LineHeight) / 2, new Color(230, 160, 60)); }
            if (a.ApCost > 0) c.Text(a.ApCost.ToString(), b.X + 3, b.Bottom - Ui.LineHeight, apShort ? new Color(200, 60, 60) : new Color(215, 215, 205));
            c.Frame(b, hot ? new Color(230, 160, 60) : Grey);
        }
    }
}
