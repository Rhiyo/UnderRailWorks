# Your mod in multiplayer

!!! note "Experimental"
    Co-op (2-4 players, a lobby from the main menu, everyone with their own character) is a mod in development and
    not released yet. Works' multiplayer API (`Simulation`, `Online`, `PlayerScreens`, parts of `Party`) is built for it
    and [experimental](Versioning.md) like the rest of the API. This page is what a mod needs to know to work in a
    co-op game without being written for it.

## How a co-op game runs

- **The host's game is the real one.** Every mod runs on every machine, but only the host's world counts: what your
  handlers change there (spawns, items, quests, health) is what everyone sees.
- **A joiner's game is a copy** of the host's, kept in step from the host. On a copy, Works' calls that change the
  world (`World.Spawn`, `World.Place`, items in and out of bags and containers, experience, travel...) do nothing,
  so a mod can't make something only one player sees. `Simulation.IsMirror` says whether this game is such a copy.
- **Things made or changed during play reach the copies.** Objects the host's game makes in a zone (a trap or mine
  laid, an object a script or your mod adds with `World.SpawnObject`) appear on the joiners' copies as passive copies
  with the same id (`World.SpawnCopy`), and scenery a map script changes in place (a gate opened, a barrier hidden:
  `WorldObject.SceneryState`) follows there. Co-op sends them; your mod only changes the host's world.
- **"The player" is whoever acts.** While a party member does something (uses an object, takes an item, gains XP,
  talks), `World.Player` is that member for your handlers (`Party.Acting` says who), so a mod written for one player
  does for them what it would do for the player. Outside an action `World.Player` is this machine's own player: right
  for a HUD, a minimap or a window.
- **Popups go to the right screen.** `Ui.Ask`, `Ui.AskNumber`, `Ui.Confirm`, `Ui.Choose` and `Notify.Log` called during
  a member's action are shown on that player's screen, and the answer comes back to your callback on the host.
- **Keys and buttons.** A mod's key or button pressed on a joiner's machine runs there; if its handler tries to
  change the world (refused on the copy), it's run again on the host with that player as `World.Player`.

## What to do in your mod

1. **Say whether every player needs it.** In `mod.json`, `"multiplayer": "client"` for a mod that only changes this
   player's own screen (a minimap, a HUD layout, a tracker): the others needn't have it. The default, `"both"`, means
   every player needs it at the same version; a joiner with a different set is refused, with the list of what differs
   ([mod.json](ModJson.md)).
2. **Mean "the players" when you mean them.** `Party.Members` is the player and the characters the other players
   play (living, in this zone); `Party.Contains` asks about one. Use it where a rule is about everyone (healing the
   group, checking who is near), and `World.Player` where it's about the one acting or this screen's player.
3. **Change the world through Works' calls**, not by other means: they're the ones that do nothing on a copy. On a
   copy, only show things.
4. **Keep per-save data in `SaveData`**: it lives with the host's save, like the rest of the world.

Members for a multiplayer mod itself (running a lobby, sending the world, showing another machine's fight) are in the
[API reference](api/index.md) under `Simulation`, `Online`, `PlayerScreens` and `Party`.
