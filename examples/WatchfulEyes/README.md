# Watchful Eyes

Open a container that isn't yours and it tells you, before you take anything, who would see the theft, or that nobody
is looking. Optionally, a lock pick or hack attempt in view of a guard fails instead of starting a fight.

- **What it teaches:** a container event (`Containers.Opened`, `Container.IsOwned`, `Container.IsOwner`,
  `Container.Witnesses`), changing a lock attempt (`Locks.ModifyAttempt`, `ObjectLock.Witnesses`, `Force`), and messages
  over the player and in the log (`Notify.OverPlayer`, `Notify.Log`).
- **Try it:** copy `build/Mods/WatchfulEyes` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Open someone else's container in a town, with
  and without people around. "Refuse to pick a lock while watched" is in Options -> Works.
- **Tested:** `tools/smoketest/examples.sh` checks that it loads and registers. By hand: opening someone else's
  container while watched, a guarded lock.
