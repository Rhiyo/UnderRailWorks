# Co-op: TODO

Open work for whoever picks Co-op up next (person or agent). How things work and why: NOTES.md. Tick items off by
removing them, with the commit that did it.

## Open

- **Placed objects aren't copied.** Mines, traps and other things a player puts down during play exist only in the
  game where they were placed. A joiner's copy doesn't get them. The map's existing objects are synced (switches,
  locks, removals: OBJ/OBJGONE, per zone). **Measured, so don't redo it:**
  - Setting a trap (c11, e.g. bear trap ability blb, target type TrappableSpot) builds a new c5x in code: look
    (alv/cd0), the trap (ed2: owner, damage from the setter's Traps skill), a container aspect (bim). It is added
    with `Area.a(entity)`, plus a trigger (cos) with `Area.b(trigger)` that sets it off. Map triggers are already
    refused on a joiner's copy, so the copy would only need the entity.
  - **Packing the entity with the game's serializer (eoq, dds binder, eh9.c) fails** under Works: "Failed to retrieve
    method element name for method 'Void a(System.Object, a8f)' declared in type 'dlx'". dlx is the field-of-vision
    system, subscribed to the **tiles'** (ak1) events. The entity's data reaches the map tiles it stands on, so one
    entity drags in pieces of the live map. It isn't standalone, and retrying for 10 s doesn't help. The game's own
    save of the zone with the trap works (checked), so the zone save goes another way.
  - Ways left:
    - (a) Extract the entity from a stored copy of the zone (Zones.Export, deserialize, find it by id). Its tile
      references then point at copies: untested.
    - (b) Run the same placement on the joiner's copy (the setter's copy, the item, the tile) under
      Simulation.Apply, and map the host's entity id to the copy's, so OBJGONE still finds it.
    - (c) Send only what's needed to draw it (sprite, tile), as a marker.
    - (b) looks the most robust. Its details: the placement is `c11.a(ak1 tile, coh item, out c5x made, bool
      scripted = false, int difficulty = 1, string extra = null)`. With scripted = true it places without a setter
      (no "(player)" suffix, no owner, no skill maths, no hostile check), from given values: the ed2's d and f. But c11
      derives from a6k : dvv (the action that runs, with its context vg()), not from the ability definition (blb : dg1 :
      c0r : ehl). So the joiner needs the right c11 subclass for the trap kind and its context. The copy also gets a
      new GUID: map host id -> copy id for OBJGONE.
  - Test tools: `wt.settrap <name> <x> <y>` (UseAbility; the tile must be next to the setter and trappable),
    `wt.toquick`, `wt.objnear <x> <y> [r]`; giving `traps\beartrap`.
- **A joiner's lockpicking through the real UI.** In game you right-click the lockpick, then click the door. As the
  joined character on the host it works (Works' UseAbility(lockpick, container)). Nobody has driven it from a joiner's
  screen end to end yet. Needs a mechanical lock: the test save's zone has only electronic doors (Haxxor).
- **Terminals opened by a real object.** Computer dialogs (ai9, cc4, yf -> ps.amv -> the same zq window as
  conversations) were tested only by opening the dialog directly (`wt.talk Mira interfacing\sgs_medicalcomputer`).
  Using an actual computer object as a joiner hasn't been tested: the test zone has none.
- **Hacking (Haxxor) by a joiner:** not tested at all.
- **Test content for the three items above:** the test save's zone has no mechanical lock and no computer
  object. `wt.travelto lu-southgatestation elevatorEntrance` takes a co-op test game to South Gate Station (both
  games followed). Its entrance area has only a key-only door, unlocked lockers and monitors. Its north exit
  (`wt.exit 16 0`) didn't load the next zone in a test. Easiest: a save that already stands near a computer and a
  mechanical lock (passed as `SAVE=<folder>`).
- **The host's view is black in a conversation with someone out of sight.** Seen, not looked into: a joiner in
  the start room starts Waylon's conversation (he is in another room): the host's screen shows the conversation over
  a black world, and so does the joiner's (it follows the host's camera). The log says "conversation: the view on
  Mira, who started it". coop.sh's `host-conversation.png` has shown this since at least Dec 8; with host and joiner
  standing by the NPC the room shows. In coop-talkshop.sh's screenshots (`SHOTS=<folder>`, `6-ended-host.png`) the
  world was still dark after the conversation ended. Measure where the camera is (Camera.Position against the
  starter's and the NPC's place) before changing anything.
- **MYSHEET: the joiner no longer sends it.** With it held back, the whole co-op suite passed once the
  host took a joiner's new level itself (LEVELUP carries the level). The host's MYSHEET handler is left in place, but
  nothing sends to it. Next: remove it after some real play. Watch joiners' logs for "my character changed here
  without the host (not sent): ...", which names an action still made locally (the host's next SHEET undoes it); move
  that one to a request.

## Checks to keep in mind

- After a change, run the relevant test only while iterating. At milestones, run the full suite in three lanes. Ports
  are in each script.
- Anything that exports the host's player (`SheetOf(World.Player)`) closes the host's open game windows. Only do it
  with no window open and no conversation going.
- Anything sent per zone must carry the zone id: the host and a joiner can be in different zones for a while.
