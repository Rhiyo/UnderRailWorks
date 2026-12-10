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
- **Locks, what's left** (a joiner's picking and hacking from their own screen work: NOTES.md, "Lockpicking and
  hacking"; `coop-locks.sh`). Measured or not run:
  - **A plain click on a locked container tells the joiner nothing.** The game says "Locked (lockpicking 90)." in
    the log and over the lock, to its own player only; the joined character walks there and that's all. (A locked
    door: Co-op answers "that door is locked" at once, in its own words, without the walk and without trying a key.)
  - **The words over the lock go early**: the host's answer to a joiner's ability is their whole character, which
    rebuilds their HUD about 2 s later and takes the floating text with it (the log line stays).
  - **Not run:** XP for a lock (the test save is Oddity XP: the game gives none; Classic gives it to the picker,
    through CoopXp's rule); a hack that fails for skill on a real lock (the same check and message as a pick's; the
    zone's hard electronic lock, the box at 1,2, isn't clickable on screen); a guarded lock from a joiner's screen
    (its owners turning hostile was only seen with the host's own commands); the game's pick and hack sounds on the
    joiner's machine (the game plays them for its own player only; the host passes on the outcome, no sound).
- **Terminals, what's left** (a real computer opens for everyone, for the host's character: NOTES.md, "Terminals").
  Only the personal computer was run. Not run: the laptop with access levels at 17,17 and the elevator's panel at
  25,0 in the test zone (the panel starts its conversation by name: Works' other path for the rule), a vending
  machine (it then sells to the host's character, for the host's charons: is that wanted?).
- **A joiner's conversation window doesn't come back after their character is sent again.** Seen once: with the
  terminal's conversation open, the host gave the joiner's character an item (`wt.giveto`); their character arrived
  again ("the player is now Mira": the HUD is rebuilt) and their conversation window was gone while the host's went
  on. Their keys did nothing until the host ended it.
- **The host's view is black in a conversation with someone out of sight.** Seen, not looked into: a joiner in
  the start room starts Waylon's conversation (he is in another room): the host's screen shows the conversation over
  a black world, and so does the joiner's (it follows the host's camera). The log says "conversation: the view on
  Mira, who started it". coop.sh's `host-conversation.png` has shown this since at least Dec 8; with host and joiner
  standing by the NPC the room shows. In coop-talkshop.sh's screenshots (`SHOTS=<folder>`, `6-ended-host.png`) the
  world was still dark after the conversation ended. Measure where the camera is (Camera.Position against the
  starter's and the NPC's place) before changing anything. Measured since with a terminal's conversation
  (`coop-locks.sh`; host, joiner and computer in one room): 2 s after it opened the world was black on both screens
  (pixels 0,0,0) with the host's camera on the computer (28.45, 23.6) and the players drawn (`wt.near` gave their
  screen boxes); 4 s after, and a minute after, the room showed. So there it is black for a few seconds after the
  camera jumps, not for the whole conversation.
- **Forced movement and gathering, what's left** (both rules work in the test zone: NOTES.md, `coop-together.sh`).
  Not run, so play-test them:
  - **The game's own scripts within a zone.** The test moves the host's character with the call those scripts
    make (`Character.TeleportTo`), not with a script (a lift's conversation to another zone is run for real): a
    ladder inside a zone, a dialog's "move the player to a waypoint", a cutscene's placement, a lift between two
    places of one zone, the Deep Caverns ride and its exit lift (the one that removes whoever else is aboard: `Party.Safeguards`, also never
    run in a scene).
  - **A script that writes the player's position directly** (seen by Works only as a jump of more than 3 tiles
    between two updates; a shorter one brings nobody).
  - **A joiner moved alone by a script** (their own ladder, a trap door): their move reaches every copy, nobody
    follows them. Into another area of the zone their copy isn't sent the world (only the host's move does that),
    and a joiner's copy shows the host's area: areas within a zone aren't mirrored in general, also when the host
    walks through a door between two (not looked into).
  - **Gathering into a cramped place**: the tiles are free floor connected to the player the fight started on,
    within 3 tiles; with none free the far player stays where they are (logged).
  - **An exit walked onto with a player far away** must still be refused (Works now asks `Party.NeedTogether` only
    when the trigger of the exit stepped onto sends the character; it logs "party: <who> can't EnterZone ..."). By
    the game's code the exit trigger (cdo) calls the zone change directly, so it should be; not run since the change:
    Station Alpha level 5 has no exit tile (`wt.exits` listed none). Also a joined player stepping onto an exit.
  - **More than two players**, a joiner who left (their character is brought along by forced movement, not gathered
    for a fight), a fight that starts in another area than a player's.
  - Seen on the joiner's side when their world is sent again while they are in one (also after any travel):
    "Error occurred while updating behavior ('ezj') of entity ... Security Camera" (the old world's cameras while the
    new one loads) and "message POS: NullReferenceException" (the host's positions for the new zone before the
    joiner has it). Both pass; neither looked into.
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
