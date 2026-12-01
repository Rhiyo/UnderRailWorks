# Noisemaker

An example mod for UnderRailWorks (a player's suggestion): a gadget that distracts enemies.

Put a Noisemaker in a quick slot and throw it at a spot, the way you throw a flare: the same targeting, the same AP
cost in a fight, the throwing animation and the flight. Where it lands (a throw can go a little wide, as a flare's
does) it ticks for a few seconds, without a flare's light, and everyone within earshot whose AI follows up noises
goes to see what it was: most armed humans and guards, and dogs. Rathounds don't, and nor does anything else whose AI
lacks the game's noise branch (`Ai.CanInvestigate` says which). The game's own enemies do the same when they half-see you sneaking: they bark their "heard a noise" line,
walk to the spot (or as close as they can get), and then go back to what they were doing. They don't turn hostile
or come looking for you. The Noisemaker is used up when thrown. In a fight, those already fighting ignore it.

- **Getting one:** craft it (Devices: a Digital Timer, skill 15, and 2 Electronic Scraps make 2), or buy one
  from Big Bret in South Gate Station.
- **Settings** (Options -> Works): how far it's heard (3-25 tiles, default 10) and how long it ticks (2-15 s,
  default 5). Walls don't block it, the same as the game's own noises.

## How it's made

It uses only Works' public API. [`Noisemaker.cs`](Noisemaker.cs) has about 85 lines:

- `Items.Add` copies the game's flare, so the item gets the flare's whole throw: the game's own targeting cursor,
  range, quick slot, AP cost, animation and flight, and the game uses one up. `Icons.SetItemIcon` gives it
  `noisemaker.png`. `Crafting.AddRecipe` and `Stores.AddRestock` make it available.
- `Items.Landing` runs when the thrown item reaches the tile it lands on, before the flare would light. `ItemUse.Tile`
  is that tile. The mod sets `Cancel`, so the flare's own landing (the burning flare, its light and sounds) doesn't
  happen, and starts the ticking there instead.
- Being a copy of the flare, it shares the flare's 5-second cooldown: right after throwing a flare (or a Noisemaker)
  the game won't let you throw the other.
- `Stealth.MakeNoise(tile, radius)` sends the NPCs. It's built on `Ai.Investigate(npc, tile)`, the low-level call
  that sends one NPC; `Ai.CanInvestigate` says whether an NPC's AI can do it at all.
- `Sound.Start(this, "ExplosiveTick", loop: true)` is the ticking. Its `Volume` follows your distance from the spot,
  and it stops after the set time, when you leave the zone, or when a game is loaded.
- `ModConfig` provides the two settings.

The requests the NPCs get are the game's own (a stock type in their AI's properties), so saves stay loadable without
the mod. Without the mod, a Noisemaker still in your bag shows as an unknown item.
