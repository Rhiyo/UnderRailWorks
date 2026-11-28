# Co-op: TODO

Open work for whoever picks Co-op up next (person or agent). How things work and why: NOTES.md. Tick items off by
removing them, with the commit that did it.

## Open

- **Placed objects aren't copied.** Mines, traps and other things a player puts down during play exist only in the
  game where they were placed. A joiner's copy doesn't get them. The map's existing objects are synced (switches,
  locks, removals: OBJ/OBJGONE, per zone). Copying a new entity means serializing it (b0b's GetObjectData: E4:*
  fields, its aspects), which is risky. Find out what a placed mine is (entity and aspects) and whether it can be
  rebuilt on the copy from a few fields (type, position, owner) instead.
- **A joiner's lockpicking through the real UI.** In game you right-click the lockpick, then click the door. As the
  joined character on the host it works (Works' UseAbility(lockpick, container)). Nobody has driven it from a joiner's
  screen end to end yet. Needs a mechanical lock: the dgg test zone's doors are all electronic (Haxxor).
- **Terminals opened by a real object.** Computer dialogs (ai9, cc4, yf -> ps.amv -> the same zq window as
  conversations) were tested only by opening the dialog directly (`wt.talk Mira interfacing\sgs_medicalcomputer`).
  Using an actual computer object as a joiner hasn't been tested: the test zone has none.
- **Hacking (Haxxor) by a joiner:** not tested at all.
- **MYSHEET is still there.** Moves, splits, level-ups and crafting are requests the host enacts. MYSHEET (the
  joiner's whole sheet sent back) is left for anything not moved yet. List what still depends on it, move those, then
  remove MYSHEET.

## Checks to keep in mind

- After a change, run the relevant test only while iterating. At milestones, run the full suite in three lanes. Ports
  are in each script.
- Anything that exports the host's player (`SheetOf(World.Player)`) closes the host's open game windows. Only do it
  with no window open and no conversation going.
- Anything sent per zone must carry the zone id: the host and a joiner can be in different zones for a while.
