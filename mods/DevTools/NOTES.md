# Dev Tools: notes for whoever works on it next (person or AI)

What the code doesn't say.

- **Nothing happens without a launch option.** Every shortcut is switched on by a `-devtools-...` launch option
  (Steam: after `%command%`; test runs: `launch.sh ... -- -devtools-quickchar accept`); with none it only logs
  "no launch options". Keep it so: a player who installs it by accident must see no change. It is `"multiplayer":
  "client"` for the same reason (it changes only this player's own creation screen).
- **Not even Works' test console commands** (help "(tests)": `works.newgame`, `works.usables`, `works.tradebuy`...):
  they exist only in a test run (`UNDERRAILWORKS_TEST=1`, `Commands.TestCommandsOn`). For a while they also came on
  while Dev Tools was loaded; that was taken out, as it broke the rule above. nomods.sh checks they are off in a run
  without the variable.
- `-devtools-quickchar [accept]` fills a new character's creation screen with a random valid build through the public
  API only (`CharacterCreation.Opened`, `RaiseAbility` / `RaiseSkill` / `TakeFeat`: the screen's own rules, so the
  build is one a player could make), and with `accept` accepts it half a second after the screen is up. The console
  command `devtools.quickchar` refills the open screen.
- Its use: getting through character creation in a test without the clicks (TODO.md: a new game straight after
  creation in the save tests). The log line `quick character <name>: ...` lists the build; "left a/s/f" means points
  the screen wouldn't spend.
- A new shortcut: another `-devtools-<name>` option read in `Load`, documented in the header comment and mod.json's
  description.
