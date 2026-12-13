# Your mod in multiplayer

!!! note "Experimental"
    Works itself has no multiplayer: a multiplayer mod (such as Co-op, in development and not released yet) builds it
    on a few general pieces of Works' API, [experimental](Versioning.md) like the rest of it. This page says what
    those pieces mean to any mod, so it works in such a game without being written for one.

## What Works offers and what it means to your mod

- **The party** (`Party`). `Party.Members` is the player and the characters a mod added with `Party.Add`: characters
  that count as players because someone else plays them (living, in this zone); `Party.Contains` asks about one.
  While a member does something Works raises an event for (takes an item, gains XP, opens a container, equips,
  crafts), `World.Player` is that member for your handlers (`Party.Acting` says who), so a mod written for one player
  does for them what it would do for the player. Outside such an action `World.Player` is this machine's own player:
  right for a HUD, a minimap or a window. `Party.Add`'s comment lists everything adding a member switches on.
- **Party rules** (`Party.SetRule`): which of the game's player-only rules also count the other members (map
  triggers, faction armour, NPCs' reactions, traps, fights going on while any member is noticed, scripts sparing
  them). Each is off until a mod turns it on.
- **A copy of another game** (`Simulation.IsMirror`). A multiplayer mod may run a game as a copy of another one, kept
  in step from there. On a copy, Works' calls that change the world (`World.Spawn`, `World.Place`, items in and out
  of bags and containers, experience, travel...) do nothing, the map's triggers don't fire and no conversation
  starts, so no mod makes something only that machine would see. `Simulation.IsMirror`'s comment lists everything a
  copy refuses.
- **Who needs your mod** (`"multiplayer"` in mod.json). `"client"` for a mod that only changes this player's own
  screen (a minimap, a HUD layout, a tracker): `Mods.Running(true)` leaves it out of the mods that must match, and
  `Mods.Match` leaves it as it is. The default, `"both"`, means every player needs it at the same version
  ([mod.json](ModJson.md)).

## What to do in your mod

1. **Say whether every player needs it**: `"multiplayer": "client"` or the default `"both"`, as above.
2. **Mean "the players" when you mean them.** Use `Party.Members` where a rule is about everyone (healing the group,
   checking who is near), and `World.Player` where it's about the one acting or this screen's player.
3. **Change the world through Works' calls**, not by other means: they're the ones that do nothing on a copy. On a
   copy, only show things.
4. **Keep per-save data in `SaveData`**: it lives with the save, like the rest of the world.

A multiplayer mod may do more for other mods in its games (Co-op, for one, shows a mod's popups on the screen of the
player they're for); its own documentation says what. The members a multiplayer mod is built on (sessions and
players online, sending the player's orders elsewhere, showing another game's fight) are in the
[API reference](api/index.md) under `Simulation`, `Online` and `Party`.
