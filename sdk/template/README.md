# Mod template

1. Install UnderRailWorks into the game. Install the .NET SDK (8 or newer).
2. Copy this folder (and `../UnderRailWorks.Mod.targets`, or fix the `Import` path in `MyMod.csproj`), and rename
   `MyMod` where it appears: the folder, `MyMod.cs`, `MyMod.csproj`, `<AssemblyName>` in it and the id in `mod.json`.
3. `dotnet build` builds the mod and copies it to the game's `Mods/MyMod`. Start the game.
4. `dotnet build -t:PackMod` makes `bin/MyMod-1.0.0.zip` to share.

Set `UnderRailPath` if the game isn't in Steam's default folder. The API is in the `UnderRailWorks` namespace;
start with the [Modding guide](../../docs/ModdingGuide.md) (the rules, and what to do when Works lacks something), then
the [Cookbook](../../docs/Cookbook.md), or the same pages on the website, https://rhiyo.github.io/UnderRailWorks/.
The examples are in [`examples/`](../../examples) and [`mods/`](../../mods).
