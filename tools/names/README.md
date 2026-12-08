# Game names tools

UnderRail's types and members have scrambled names that change with each game build. Works keeps the readable layer
(`src/Runtime`) tied to one game version; these tools find what changed.

- `GameMap.cs`: recovers what it can of the original names from the game exe (the save code's `"ClassName+_Field"`
  strings, save tags, names the obfuscator kept). `mono GameMap.exe underrail.exe map.tsv` writes one line per type.
  On 1.3.1.2: 8,746 types (8,630 scrambled), 288 named from the save code with 951 of their fields, 3,501 with a save tag.
  The output is generated from the player's game and not committed.
- `Remap.cs`: after a game update, `mono Remap.exe old.exe new.exe dist/UnderRailWorks/UnderRailWorks/UnderRailWorks.dll` (built against the old one) lists every game type
  and member Works uses with its new name, or UNMATCHED. It matches by clues that survive a rebuild: save tags (old
  saves store them, so the game must keep them), save-code names, kept names, strings, and the shape of the code
  (base types, signatures and field types in terms of types matched so far, repeated until nothing changes), then
  members by kept name, save name, signature and body (opcodes, strings, framework calls).
- `test-remap.sh [seeds]`: scrambles a copy of the game (every scrambled name replaced at random, as a new build
  would) and checks Remap's answers against the scrambler's record. Last run: 1,346 of 1,346 right (with less of the
  game used by Works, earlier runs: 514 of 514, 324 of 324, 162 of 162). A real
  update also changes code, which this doesn't simulate: changed members come out UNMATCHED (fix by hand), and
  the build and the launcher resolve every game name compiled into UnderRailWorks.dll against the exe
  (`src/Installer/GameRefs.cs`: a missing one fails the build, and refuses the launcher's patched game with the names),
  and `GameNames.Check` at startup checks Works' reflection lookups. Neither catches a name that now belongs to a
  different member of the same shape: the in-game tests do.

## Whole game, across a real update

`mono Remap.exe --all old.exe new.exe [list]` matches every scrambled type of the old build, then their fields and
methods. `--holdout` does the same without save tags and save names, then scores the answers on the tagged types
(the game must keep tags: old saves store them). The old build came from Steam's public `v1.2.0.23` branch (depot
250521, manifest 2191525044638884374; `underrail.exe` MD5 24bd10676c43c4620c17afa877b906d3), downloaded with
DepotDownloader `-filelist` (needs the login of a Steam account that owns the game) or the Steam console's `download_depot`. A `legacy` branch has
1.1.1.6.

1.2.0.23 -> 1.3.1.2 (the anniversary update, real code changes):
- `--all`: 7,180 of 8,598 scrambled types matched (83%). In the matched types: fields 99% (15,608/15,716), methods
  99% (46,326/46,410).
- `--holdout`: 3,275 right, **0 wrong**, 633 unmatched, of 3,908 tagged types. The shape matching answers 84% of the
  time and was never wrong.
- Unmatched (1,418): 503 compiler-generated nested types (closures, iterators: nobody targets them by name), 892
  top-level (330 of them tagged), holding 4,941 of 51,738 methods (10%). Some were removed in 1.3 (the console
  classes went in 1.3.0.15).
- Found and fixed by this run: nested types were matched by name as if their names were kept (`b2n/a` paired with
  whatever was `b2n/a` in the new build; 314 tagged types keep their scrambled name across these builds by chance).
  The scramble test never repeats names, so it couldn't see it.

## Stable names for the whole game: the name map

As Fabric's "intermediary" names for Minecraft: every type, field and method of the game gets a name that stays the
same across builds; Works' `GameCode` resolves them at run time (`src/Runtime/GameCode.cs`), so mods' Harmony
patches on stable names survive updates.

- `mono Remap.exe --map <underrail.exe> <version> <out.tsv> [--from <old.exe> <old.tsv>]` (`NameMap.cs`): a map;
  with `--from`, carried from the old build's map (matched things keep their names, new ones get new names). Names:
  the real name where the exe keeps it or its save code shows it, else `T00001`-style ids; members `F1`/`M1` per type
  (kept names stay, overloads `#2`). Text (TSV): `type`/`field`/`method`, stable name, scrambled name, field type or
  signature, source, `first`/`carried`/`new`/`gone`.
- **Published names never change.** Once a map with a name has shipped, mods may have it compiled in, so
  it stays, also when a better one turns up (a real name found later for `T01234`, a clearer member name). The better
  name is added **as a second row** for the same thing, right below the first, with `alias` in the source column
  (same scrambled name and type/signature; for a member, under its type's first name). Then:
  - lookup works by either name (`GameCode.Type`, `Field`, `Method`; an alias type name finds the members listed under
    the first name);
  - reverse lookup (`GameCode.NameOf`) gives the **first** row's name, the one published first;
  - carrying (`--from`) keeps every row of a thing, the first one first, so the alias survives later game updates.
  Never edit or delete a published row, and never put the alias above the original.
- **A published name is never given to anything else.** A member that comes out unmatched in a new build (removed, or
  changed past matching) keeps its rows with state `gone` and no scrambled name: GameCode finds nothing by it, and
  carrying keeps the row. New `F`/`M` numbers in a type count on past every name the type ever had, so `M5` can't
  come back as another method after `M3` and `M5` were rewritten (types already have the header's `next`).
- `maps/names-<version>.tsv`: the committed maps, one per game build, each carried from the one before (names only,
  no game code). `build.sh` ships the one whose MD5 matches the game it builds against as
  `UnderRailWorks-names.tsv`; none: a warning, and GameCode returns nothing.
- **Keep each build's exe** (for example `<your exes folder>/<version>/underrail.exe`, outside the
  repo): carrying needs the old build, and a game update replaces `underrail.exe`.
- **After a game update:** `mono Remap.exe --map <new underrail.exe> <new version> maps/names-<new version>.tsv
  --from <old underrail.exe> maps/names-<old version>.tsv`, then `works.gamecode check` in a game run: every name
  must resolve.
- Tests:
  - `test-namemap.sh [seeds]` carries the map to a scrambled copy and checks every carried name against the
    scrambler's record (`--check-map`), and that a member made unmatched is retired (`gone`, kept through a second
    carry) with its method renumbered past it.
  - Last run: 76,474 right, **0 wrong**, 3,603 not carried, of 80,077 (seeds 1-3).
  - Real update 1.2.0.23 -> 1.3.1.2: all 3,477 tagged types kept their stable name (0 different, 0 lost);
    948/948 fields with save names.
  - `works.gamecode check` in game (1.3.1.2, 64-bit FNA): 8,756/8,756 types, 71,321/71,321 members resolve.
- The matcher grew three clues for this, all checked by the real-update holdout (0 wrong; 3,765 of 3,908 tagged
  types answered, 96%):
  - look-alike types paired in declaration order when a shape has as many unmatched types on both sides;
  - types known by who uses them (matched types deriving from, implementing, holding or passing them);
  - save names used only when unique. A non-unique one paired the wrong bool field once.
