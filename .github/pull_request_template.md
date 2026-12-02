## What this changes

<!-- What and why, in a few lines. Link the issue it closes (Closes #123). -->

## Checklist

- [ ] `./build.sh` passes with no new warnings.
- [ ] No game files, decompiled game code or game credentials in the diff.
- [ ] Public API changes follow API-RULES.md (comments written from the code, one argument object per event), and
      CHANGELOG.md has a line under "Unreleased" for each rename, change or removal.
- [ ] The generated docs (`docs/API.md`, `docs/Console.md`, `docs/Cookbook.md`) are committed with the code, and
      hand-written pages that mention what changed are updated.
- [ ] Saves and config.dat stay loadable by the unmodded game (or this doesn't touch them).
- [ ] Mods in `mods/` and `examples/` use only Works' API.
- [ ] A test covers the change (a `wt.*` command + a smoke check, or a unit test), or it says why none can.

## Tests run

<!-- There is no hosted CI: every test needs the game. List what you ran and paste the result lines, e.g.
     "tools/smoketest/hooks.sh: hooks test: 31 passed, 0 failed", or attach a screenshot / log excerpt
     (UnderRailWorks/UnderRailWorks.log) for what you checked by hand. Say if you couldn't run the game tests. -->

-
