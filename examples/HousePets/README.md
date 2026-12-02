# House Pets

Jyles at the Core City Housing Corporation gets a Companionship catalogue: a cat or a dog, delivered to your house
once its ground floor is renovated. Pets wander the living room. Talk to one to pet it, name it, feed it, or take it
along; a pet about to be badly hurt bolts for home.

- **What it teaches:** adding to a game conversation (`Dialogs.Patch`: `AddOption`, `Branch`, `OptionGrayed`), the
  player's house (`PlayerHouse.Zone`, `PlayerHouse.Renovated`, `PlayerHouse.RoomTiles`), characters placed each visit
  (`World.Place` with a `When` condition, `World.Placed`), a conversation per pet (`Dialogs.Add`), following and
  stopping (`Character.Follow`, `StopFollowing`, `Party.FollowerArrived`), cancelling damage
  (`Combat.ModifyIncomingDamage`, `Cancel`), a text prompt (`Ui.Ask`) and per-save data (`SaveData.Of`).
- **Try it:** copy `build/Mods/HousePets` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). In Core City, ask Jyles about renovating your
  house: a new option asks for a pet. Renovate the ground floor and go home. Prices and the most pets are in Options
  -> Works.
- **Tested:** `tools/smoketest/examples.sh` checks that its option is in Jyles' conversation, found by the line's
  GUID. By hand: buying a pet, naming, feeding and taking it along.
