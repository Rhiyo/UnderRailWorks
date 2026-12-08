# Mod template

Replace this file with your mod's own page: the build copies it into the mod's folder and its zip.

The walkthrough is "Your first mod": https://rhiyo.github.io/UnderRailWorks/FirstMod/

1. Install UnderRailWorks into the game, and the .NET 10 SDK.
2. Copy this folder out of the game folder and rename `MyMod` where it appears: the folder, `MyMod.cs` (and its
   classes), `MyMod.csproj` (and `<AssemblyName>` in it), the id and name in `mod.json`. Keep `id` (letters,
   digits, `_` and `-`) and `works` (the lowest Works version the mod needs): Works refuses a mod.json without
   either. The build rules come from the installed Works (`UnderRailWorks/sdk/UnderRailWorks.Mod.targets`, imported
   by the project): nothing to copy.
3. `dotnet build` builds the mod and copies it into the game's `Mods/MyMod`. Start the game: the Mods screen lists
   it, and `UnderRailWorks/UnderRailWorks.log` says "mods: MyMod: loaded".
4. `dotnet build -t:PackMod` makes `bin/MyMod-<version>.zip` to share (the version from `mod.json`).
5. Add a 256x256 `icon.png` next to `mod.json` (or name another picture with mod.json's `"icon"`): the Mods screen
   shows it on the mod's card (without one, the UnderRailWorks logo), the build copies it with the mod, and
   Thunderstore needs one too, as the package's icon.

Set `UnderRailPath` (the game folder) if the build doesn't find the game. The API is in the `UnderRailWorks`
namespace; the guides, the Cookbook and the API reference are at https://rhiyo.github.io/UnderRailWorks/.
