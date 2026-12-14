# Co-op: TODO

Open work for whoever picks Co-op up next (person or agent). How things work and why: NOTES.md. Tick items off by
removing them, with the commit that did it.

## Open

- **Rule questions for the owner** (found in the Dec 14 hunt; nothing decided):
  - A joined character opens closed doors on its way whatever the options say (on the host it is no player; the game
    option "Automatically open doors" is the host player's own). Should it follow the joiner's own option?

- **The host's menus over a running world, what's left** (NOTES.md, "The host's menus and the pause"). Not run: a
  zone change with the host's menu open (the menu is closed first; `Zones.Leaving`), a fight starting on the host
  while their Escape menu or level-up is open, Save / Load / Options opened from the Escape menu while joiners act
  (the save itself still stops the world: the game's save workflow), the split popup.

- **Things made during play and scripted scenery, what's left** (traps laid by either side, scenery a map job changes
  and a map character taken away reach the copy: NOTES.md, `coop-objects.sh`). Not run, so play-test them:
  - Setting traps and mines off by walking is run (`coop-traps.sh`), with a neutral NPC as the walker: a hostile
    one in a fight (its AI walks around traps it knows) not. A joiner's click on a copied trap disarms it
    (`coop-objects.sh`); not run: a failed disarm (the trap going off on them), a mine, a trap from the save.
  - Who knows a trap: the host shows a trap any player knows to the host's character, but a joined character isn't
    marked as knowing the host's (coop.trapobjs: "asd:knows Mira:no"), and knowing steers a walk around it (the
    path's cost). Not measured whether a joined character's walk crosses a shown trap it would avoid in single player.
  - Real scripted scenes in the campaign (the test runs the game's own "set tile formation modifiers" job by hand and
    sets opacity through Works): the GMS vault's split gates, Tchort's gate leaves, Cornell's gate, rubble, the
    wormhole rock barriers, the forger door (from the Junction report), and NPCs scripts park (Gorsky's crew, Newton,
    Cornell, Silas).
  - Effects a fight makes as entities (gas clouds, fire, electrocution) would be copied too, as still pictures with
    their own animation left out: not looked at; and changes scripts make that aren't place, blocking, opacity or a
    frame (lights, a door's own state is DOOR's) aren't sent.
  - A joined character stuck on a tile made solid in a fight (no move is made for them then).
- **Locks, what's left** (a joiner's picking and hacking from their own screen work: NOTES.md, "Lockpicking and
  hacking"; `coop-locks.sh`). Measured or not run:
  - A locked door: Co-op answers "that door is locked" at once, in its own words, without the walk and without trying
    a key (a container now gets the game's own words: NOTES.md). A key the joined character carries isn't tried.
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
- **A map script that removes every entity on some tiles** (the Tchortist library's, zone tch-lib: x 2, y 22..24 of
  its area, no player check) would take a joiner standing there off the host's map; Co-op's SpareFromScripts covers only the
  script death. Not reached in a test; a fix would spare members in that removal without touching the game's own
  moves between areas (the same call).
- **Forced movement and gathering, what's left** (both rules work in the test zone: NOTES.md, `coop-together.sh`).
  Not run, so play-test them:
  - **The game's own scripts within a zone.** The test moves the host's character with the call those scripts
    make (`Character.TeleportTo`), not with a script (a lift's conversation to another zone is run for real): a
    ladder inside a zone, a dialog's "move the player to a waypoint", a cutscene's placement, a lift between two
    places of one zone, the Deep Caverns ride (its exit lift is run in `coop-lift.sh`: `coop.scene` in the real
    zone, the joiner spared by `CoopGame.SpareFromScripts` and arriving with the host).
  - **A script that writes the player's position directly** (seen by Works only as a jump of more than 3 tiles
    between two updates; a shorter one brings nobody).
  - **A joiner moved alone by a script** (their own ladder, a trap door) within an area: their move reaches every
    copy, nobody follows them. Into another area of the zone (a blue exit, #11) everyone is brought along and the
    world is sent again (`coop-play.sh`), as for the host's own move. Not looked into: a script that moves only a
    joined character into another area (brought along the same way, by the same check, but not run), and whether
    walking through a door between two areas (no exit tile) changes the area at all.
  - **Gathering into a cramped place**: the tiles are free floor connected to the player the fight started on,
    within 3 tiles; with none free the far player stays where they are (logged).
  - **An exit walked onto with a player far away** must still be refused (Co-op's travel rule, CoopTogether.cs, asks only
    when the trigger of the exit stepped onto sends the character; it logs "party: <who> can't EnterZone ..."). By
    the game's code the exit trigger (cdo) calls the zone change directly, so it should be; not run since the change:
    Station Alpha level 5 has no exit tile (`wt.exits` listed none). Also a joined player stepping onto an exit.
  - **More than two players**, a joiner who left (their character is brought along by forced movement, not gathered
    for a fight), a fight that starts in another area than a player's.
  - **The joiner's attack preview** (#13, "95% for everything"): not reproduced. With a pistol the joiner's preview
    changes with distance and matches the host's (23% at 6.4 tiles, 11% at 11.4, `coop-play.sh`); unarmed it is the
    melee cap, 95%, on both. The report's attacks were 10 AP each (unarmed, likely). Ask for a ranged case if seen.
  - Seen in `coop-sync.sh`: the joiner's copy lists a locked door the host's game doesn't (219d2d7e at 8,9 of
    Station Alpha level 5). Not looked into.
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
