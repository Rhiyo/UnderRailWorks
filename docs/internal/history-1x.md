# UnderRailFixes 1.x: where Works came from

Works started from UnderRailFixes 1.0.8 (github.com/Rhiyo/UnderRailFixes, the released 1.x line, kept and maintained
separately). Much of the engine-fix code still has 1.x names (`UnderrailFix*`, `FixSettings`, `FixVersion`,
`UnderrailDisplayModes`). This page keeps what 1.x was, for reading that code; none of it describes how Works is built,
installed or released today (AGENTS.md, install-method.md). Moved from AGENTS.md in Dec 2026.

## What 1.x was

Display and quality-of-life fixes for UnderRail (Styg, Steam app 250520), distributed as a **patcher**: it backed up the
player's own `underrail.exe` to `underrail.exe.backup` and patched it in place (Mono.Cecil) to call `UnderrailFix.dll`,
which held all the fix logic. No launch options, no other game files touched, `--uninstall` restored the backup. Every
fix was switched at runtime from `UnderrailFix.ini` (Works doesn't read it), so toggling never needed
a re-patch.

| Fix | ini | What |
|---|---|---|
| Resolution | `ResolutionFix`, `Width`, `Height`, `SaveScreenshots` | resolution list from the monitor's modes; resolution kept in the ini (default native), config.dat keeps a vanilla value; long dropdowns scroll; no odd aspect labels; save screenshots above 2048 px show the 1080p view instead of the stock top-left crop |
| Zoom | `ZoomFix`, `ZoomDefault`, `ZoomMin`, `ZoomMax` | zoom as a 1080p screen would need it for the same view, wider limits, steps scaled |
| Interface | `UiScaleFix`, `UiScale`, `UiInsetX`, `UiInsetY`, `BackgroundFit` | whole-UI scale, insets that centre the UI while the world stays full-screen; menu backgrounds |
| DPI | `DpiAware` | Windows only: per-monitor DPI awareness before the window exists |
| Window icon | `WindowIcon` | WM_SETICON with the exe's icon |
| Frame rate | `FrameRateFix` (default off), `MaxFps` | no fixed 60 Hz timestep (0) or a fixed one at MaxFps |
| Gameplay: Occluded characters | `GameplayFixes`; `ShowCovered` (default off), `ShowCoveredPlayer/Hostile/Other` (off, keyhole, lines, dither, fill, outline), `ShowCoveredTransparency`, `KeyholeTransparency`, `KeyholeSize` | characters hidden behind scenery shown where hidden (now the Wall Vision mod) |
| Log | `Log` | 0 (default) = no log file; 1 = `UnderrailFix.log` |

In game: **Options -> Fixes** tab with a group per enabled fix (Gameplay had the subsection Occluded Characters, with a
Reset to recommended button); applied on Accept; scale/inset changes got a 15 s keep/revert countdown (the game's own
dialog). In Works this is Options -> Works, and each mod's settings have their own section.

## The 32-bit mode and Microsoft XNA

1.x patched either the 32-bit game (Microsoft XNA on Windows, Wine Mono's FNA under Proton) or, from v1.0.3, a 64-bit
mode on its own FNA (an experimental download in v1.0.3-v1.0.7, the patcher's default from v1.0.8; `--32bit` for the
other). Works kept only the 64-bit mode (DECISIONS.md: FNA / 64-bit only).

What only mattered for the 32-bit Microsoft XNA path:
- **Windows / Microsoft XNA uses the Reach profile and enforces it** (the game sets `GraphicsProfile` 0 = Reach in
  `tb`; FNA doesn't enforce it): textures and render targets <= 2048 a side, wrap addressing only on power-of-two
  textures, no separate alpha blend (colour and alpha factors must match). Screen-sized targets only where
  `ShowCovered.Fits`; above 2048 the keyhole used tiles of at most 2048 (`KeyholeTiles=1` forced them for testing).
  XNA (D3D9) also refuses a render target that is still bound as a texture: clear `Textures[0]` first.
- The runtime was compiled against Wine Mono's FNA (`WineMono.FNA`), then `Retarget.cs` pointed each XNA type reference
  at the XNA 4.0 assembly the game references (FNA facades under Wine Mono, real XNA on Windows); the 64-bit build was
  a separate `UnderrailFix64.dll` made at build time. Works compiles against `build/ref/underrail.exe` and our FNA only.
- The 64-bit mode's `sfmlnet-*.dll` were patched in place (`.backup` copies, restored by `--uninstall` and by
  installing the 32-bit mode). Works writes them into `UnderRailWorks.cache` instead.

## Building and releasing 1.x

- Output was `dist/UnderrailFix/`: `UnderrailFix.dll`, `UnderrailFix-Patcher.exe` + `Mono.Cecil.dll` (Windows, .NET
  Framework 4), `underrailfix-patcher` + `linux/` (Linux: mkbundle'd Mono), `UnderrailFix64.dll`, `FNA.dll`, `x64/`,
  `NVorbis.dll`, `UnderrailSteamHost.exe`, `UnderrailFix-Patcher-32bit.bat`.
- `./release.sh X.Y.Z "description"` packaged `UnderRailFixes-X.Y.Z.zip`.
- Release lines: `main` held everything. When `main` had work that shouldn't ship yet, a fix for the current release
  line went on `main` first, then was cherry-picked onto `release/X.Y` (branched from the last tag) and released from
  there: v1.0.2 was released from `release/1.0` (v1.0.1 + the insets clip fix). v1.0.9 and v1.0.10 came from
  `release/1.0.9`; both fixes were already in Works (checked Dec 2 2026: `a7m.aq` and `aw9.b()` looked up with the
  right flags in GameNames.cs / Options.cs, the keyhole mask drawn with the world pass's batch in Wall Vision). Works'
  release.sh still accepts `release/*` branches.

## Tested in 1.x

- Done: 5120x1440 native, 4K and 8K (UI 200%, right-drag fixed), insets (floor clicks, edge clicks, Escape dim),
  options tab basics, keep/revert countdown, zoom steps (wheel and buttons equal), save screenshots, window icon under
  Wayland, Occluded characters in the 64-bit build under Proton (all effects, keyholes for several characters,
  transitions, Tab), the Fixes tab's sliders/tick boxes/scrolling/upward dropdowns. The 64-bit mode under Proton: our
  FNA only, D3D11, menu and area music, master volume, save/load, saves and config.dat loading in the stock game,
  save screenshots, clean exit.
- Not then, and still open for Works (TODO.md): real Windows (.NET 10 + FNA), `DpiAware` on Windows, performance with
  many keyholes on a slower GPU, the Frame rate cap in game, portrait screens, the keep/revert countdown in all paths,
  older glibc distros for the Linux patcher, the GOG version, the Expedition / Heavy Duty expansions, display mode
  switching and right-drag on FNA, long sessions.

## Ideas from 1.x, not done

- Sharper scaled text: re-render the bitmap fonts from their original TTFs at the scaled size; UI art would need
  upscaling (it's painted, not vector).
- Naming: the files and assembly were to be renamed UnderRailFixes; Works renamed its own (`UnderRailWorks.dll`). Works
  migrates nothing of a 1.x install (players uninstall 1.x with its own patcher first); it only refuses to patch an
  `underrail.exe` that still references the `UnderrailFix` assembly (docs/internal/install-method.md).

## Install routes that were tried in 1.x and failed

Goal was "drop in, no launch options, delete to remove". These no-patch routes failed under Proton in 1.x, which is why
1.x patched `underrail.exe` in place; Works found one that works (the stand-in `mscoree.dll`, docs/internal/install-method.md):
- Proxy DLLs (version/dinput8/winmm): need `WINEDLLOVERRIDES`. The exe only imports mscoree. **Not true for
  `mscoree.dll` itself**: Wine loads the game folder's copy with no override (measured).
- `underrail.exe.config` `appDomainManager*` and `APPDOMAIN_MANAGER_*` env vars: ignored by Mono and by Wine Mono
  (tested). (On Windows, .NET Framework honours the config: that's the Windows start file.)
- Image File Execution Options `Debugger`: ignored by Wine (tested).
- `dllmap` on the game's native `SteamHelper.dll`: Steam-only, and first called after the loading screen is up.
- A launcher exe that patches in memory worked (an earlier version) but needs a Steam launch option.
- Shipping a patched exe = redistributing the game. Don't.
