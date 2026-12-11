# The patched game's hooks (Cecil, src/Installer/Installer.cs, and the engine fixes' Harmony patches)

The launcher builds the patched game (`UnderRailWorks\UnderRailWorks.cache\UnderRail.Game.exe`) from the player's own
`underrail.exe` with a few Cecil hooks: calls into `UnderRailWorks.dll` inserted at fixed places of the game's code
(the loader, the game object's constructor, the 64-bit layer). Everything else Works changes is a Harmony patch at run
time: the engine fixes' hooks (the second table, src/Runtime/EngineFixHooks.cs, made first thing in `FixStartup.Run`),
then UiHooks and the area classes in src/Runtime, all listed with the reason for each in
`tools/smoketest/passthrough-patches.txt`. (1.x's `ShowCovered.*` hooks are `WorldDrawHooks.*` here.) Before 0.0.1
the hooks on small game methods (the
resolution table, cnt's constructor, aw9, tb.k0/k4, SpriteBatch.Begin's callers, daj.iz, the world drawing points) were
Cecil too, for fear the JIT would inline them past a Harmony patch: measured, they are safe ("Small methods and the
JIT", below), and moved.

- **Every Cecil patch point is counted** with `Expect(what, found, expected)` before anything is written: a different
  game version stops with "this game version isn't supported (<what>: found N, expected M)". The `what` names the
  patch point that moved (`grep -n 'Expect("' src/Installer/Installer.cs` lists them, with the counts). The Harmony
  transpilers check the same way; a failing one takes its group off instead ("<group> hooks failed, so that fix is
  off" in the log, the player told on the main menu, `WorksMod.Unavailable` names it).
- **`tools/check-release.sh`** compares the patched exe's hooks with its `EXPECTED` / `EXPECTED64` lists
  (src/Build/ListHooks.cs prints them): update those lists when a hook is added or removed. It also checks every stock
  metadata token (src/Build/CheckTokens.cs, src/Installer/Tokens.cs): Works' patches add no member to a game type
  (a new member goes in a new type).
- `FixStartup.Run(version)`'s signature must never change: older patched exes call it by that name.

| Game | Hook | Purpose |
|---|---|---|
| Game subclass ctor (`enu`, first `newobj` in Main) | `FrameRate.Apply(object)` | IsFixedTimeStep / TargetElapsedTime |
| same, after it | `WindowIcon.Apply(object)` | window icon (the window exists once Game's ctor ran) |
| entry `Main` (`b7i.a`) | `FixStartup.Run(version)` | version check, DPI awareness, the engine fixes' Harmony hooks, then the mod loader. **Signature must never change.** |

The engine fixes' Harmony hooks (`EngineFixHooks`, made in `FixStartup.Run` before the mods, in this order: resolution,
dropdowns, interface scale and zoom, world drawing, Options tab, save screenshots; each group all or nothing: a failed
patch takes its group's others off and that fix is off, the player told on the main menu). Each transpiler checks the
count the patching's `Expect` checked; `tools/smoketest/passthrough-patches.txt` lists them. Equivalence with the Cecil
hooks they replaced was proven by comparing the transpiled IL of every method with the Cecil-patched
game's, instruction by instruction (identical for all 19 of the first move and all 19 of the second).

| Game | Hook | Purpose |
|---|---|---|
| `cnt` ctors / `GetObjectData` | `ResolutionStore.Default/Load/Save` | resolution via the ini; config.dat stays vanilla-valid |
| `efw.a()` / `efw.a(key)` | `UnderrailDisplayModes.List/Get` | monitor modes, nearest-size fallback |
| `egd.ToString` | `UnderrailDisplayModes.Label` | no aspect suffix (stock when off) |
| `aw9.a()` / `aw9.b()` (dropdown open/close) | `UnderrailDropdownScroll.Opened/Closed` | fit list in tab page, game's `dg8` scrollbar |
| `tb.k0/k4` | `UiScaleFix.Virtual` | layout size = interface area / scale |
| `SpriteBatch.Begin` (cp9, bc2) | `UiScaleFix.Begin5/Begin6` | UI-to-pixel transform |
| world batch `MatrixTransform` (`UrGenericSpriteBatchBase<b04, dyj>`, drl's base) | `HalfPixelFix.Projection`, then `UiScaleFix.Transform` | Direct3D 9's half-pixel offset out (`HalfPixelFix`); the UI-to-pixel transform for the world renderer |
| `daj.iz` | `UiScaleFix.InScreen` | world clickable in inset margins |
| `dka.b` `ud(1f)/uf(2f)/uf(3f)` | `UnderrailDisplayModes.MinZoom/MaxZoom` | zoom limits |
| `b5r` `aq8()` | `UnderrailDisplayModes.ShownZoom` | indicator in 1080p-equivalent % |
| `mv` `uo(step)`, `ci3` `aq8() -/+ 0.25` | `UnderrailDisplayModes.ZoomStep` | 25 points per step on any screen |
| `tb.Draw` PreferredBackBuffer reads | `UiScaleFix.VirtualWidth/Height` | loading screen |
| `GraphicsDevice.ScissorRectangle` get/set | `UiScaleFix.GetScissor/SetScissor` | clip rects |
| `Mouse.GetState()` | `UiScaleFix.GetMouse` | mouse in UI coordinates |
| `bso.abb` | `UiScaleFix.ToScreen` | cursor warp in pixels |
| `ci3.a` `a2x.c(m_t)` | `UiScaleFix.FullScreen` | world view stays full-screen with insets |
| `ci3.iv` Location set / get | `UiScaleFix.WorldLocation` / `WorldLocationGet` | shake relative to the screen |
| `a7m.b` `at()` | `UiScaleFix.FloorOrigin` | floor clicks with insets (the stock bug in game-internals.md) |
| `d0p.a(cp9, Color, Rectangle, bool, bool)` | `UiScaleFix.DimRect` | full-screen dims with insets |
| `czo.a(esj)` -> `bg1` (start / return) | `UiScaleFix.BackgroundSize` / `BackgroundPlace` | menu backgrounds ignore insets; `BackgroundFit=1` shows the whole image (letterboxed) |
| `bg1.iv` first Rectangle (draw target) | `UiScaleFix.BackgroundDraw` | the picture moves, not the control: the main menu panel is a **child** of the background |
| end of `t1.h` / `t1.d` / `d6f.a(ls)` | `UnderrailOptions.AddTab/Save/Applied` | Options -> Works tab, save, live apply + confirm |
| `tb.Draw` `ldc.i4 2048` (x2), `new RenderTarget2D`, `stfld x` | `SaveScreenshot.Limit` / `Target` / `Taken` | save screenshot: the screen's centre drawn straight into a 1080p picture (the stock code crops to the top-left 2048 px) |
| `eg0` creature outline: the `mv.w` read, the reverse-highlight `IsKeyDown`, the `bym.a(outline)` | `WorldDrawHooks.Interactive` / `Reverse` / `Add` | outline layers built for every creature Tab would outline (and during transitions), marked as ours |
| start of `a7m.a(cp9, a2f, bool, bkx)` | `WorldDrawHooks.Drawn` | world layers in drawing order |
| `a7m.a`'s `a2f.f3(cp9, bkx)` call | `WorldDrawHooks.DrawLayer` | a layer's draw, which a handler may take over (Wall Vision's keyhole: into its front picture) |
| `a7m.b(cp9, ak1)` call (in `a7m.b(ak1, e6d, cp9)`; each tile's extras after its floor: the overlay `ob.w7`, `cgr.tu` tile renderers; not layers) | `WorldDrawHooks.TileExtras` | tile extras, likewise |
| the world pass's (`a7m.vo`) first `cp9.a()` | `WorldDrawHooks.WorldStarting` | before the world batch begins (the post-processing stage binds its picture) |
| `a7m.vo`'s `SetRenderTarget(null)` after the world loop | `WorldDrawHooks.WorldDone` | after the world (keyhole holes, then the front picture onto the screen) |
| start / end of `a7m.b(cp9)` (shader pass) | `WorldDrawHooks.BeforePass` / `AfterPass` | around the game's shader pass (outlines) |

The 64-bit game (`Patch64`; [game-internals.md](game-internals.md#the-64-bit-game-on-fna-fnamode-patch64)):

| Game | Hook | Purpose |
|---|---|---|
| SFML `Music` uses in `bxt` (10) | `FixMusic.*` | NVorbis + DynamicSoundEffectInstance in 64-bit |
| `efl.SteamHelper_*` (11 call sites) | `SteamBridge.*` | 32-bit helper process |
| `enu`: `new axn()` (GOG Galaxy manager, only created when Galaxy.dll exists) | `GalaxyBridge` (implements `acv`) | Galaxy run by the same helper |
| `tb`: `(Form)Control.FromHandle(Window.Handle)` (4) + Form members | `FnaWindow.*` | FNA's window is no WinForms Form |
| end of `tb.lg()` | `FnaWindow.Hwnd` | SDL window -> HWND for `bso`'s ClientToScreen |
| start of `e6e.av3` / end of `e6e.av5` | `FnaMode.SaveTypeName` / `SavedName` | saves read any XNA/FNA name, write XNA names |
| `be3` (game formatter) `Assembly.FullName` / `Type.FullName` | `FnaMode.WrittenAssembly` / `WrittenTypeName` | same for its fallback naming |
| all type references | (Cecil) `ToFna` | XNA 4.0 assemblies -> FNA |
| `eoq`: `new GZipStream(s, Decompress)` (2: `DeserializeFromBinaryFileCompressed`, `DeserializeFromBinaryCompressed`; `FrameworkGzip`, Expect "gzip readers") | `FrameworkGZip.Open` | gzip reads stop at the first member's end, as on .NET Framework (#8). Cecil, not Harmony: eoq's readers are generic |

## Small methods and the JIT (measured)

Worry: the JIT inlines small methods (up to 100 bytes of IL, more at hot call sites with profile data) into their
callers once those are recompiled at tier 1, and a Harmony patch on an inlined method silently doesn't run there.
Measured on .NET 10.0.14 (the runtime Works ships), under Proton, with a probe mod counting every call of each
candidate (a Harmony prefix) against the Cecil hook inside it, and the JIT's own inlining decisions recorded
(EventPipe, `Microsoft-Windows-DotNETRuntime:0x1018:5`):

- Harmony (MonoMod) marks every method it patches NoInline in the runtime's MethodDesc. Every later compile refuses to
  inline it ("noinline per IL/cached result"), tier 1 and OSR included; calls matched for 6 minutes of play: tb.k0+k4
  13,383 = Virtual 13,383; bc2.w3 22,129 = Begin6; the world batch projection 3,717,910 = Transform; a7m.a 4,325,980 =
  Drawn = DrawLayer; the tile step 2,096,723 = TileExtras; a7m.b(cp9) and a7m.vo 12,620 = Before/AfterPass =
  WorldStarting = WorldDone; aw9.a/b 20 = Opened/Closed (40 dropdown clicks); egd.ToString 20,562 = Label; efw.a()
  800 forced calls = List.
- The one way a call is missed: code compiled with the method inlined **before** it was patched. Game code isn't
  compiled before `FixStartup.Run` (only Main, at tier 0, which never inlines), but **every Harmony patch compiles its
  replacement method fully optimised at once**, and inlines small game methods it calls that aren't patched yet: in
  the probe (patched after Works), efw.a(key) was missed 12,743 times, once per frame, inlined into Works' `dka.b`
  replacement; efw.a() into `t1.h`'s; cp9.a(RasterizerState) into `tb.Draw`'s, `euz.iv`'s, `a7m.vo`'s.
- So EngineFixHooks patches the small methods first and their callers after (a later patch on a caller rebuilds its
  replacement: only its last patch's moment counts), all before the mods. A mod's patch on one of these small methods
  is safe the same way; a mod's patch on a small method Works' own patches call (made earlier) can be missed in those
  replacements.
- Three older notes blamed the JIT for a patch that never ran; re-measured (a probe build counting the
  calls, one run: windows opened, two flares thrown, a zone with traps), each patched before its callers, all saw
  every call: qw.a(efk), the trap detection score: 101 postfix calls = 99 scans (amc.a(List<ak1>)) + 2 character
  sheets (dm1.b), so Traps.cs patches it directly now (it was two call-site rewrites); dka's per-window close
  one-liners: 140 calls inside 6 dka.c() and 11 dka.d() (Hud.cs keeps its state swap on c/d, it says why); ix.g9 from
  ekm.fr: both flares (Activities.cs keeps the call-site rewrite, which has the ekm at hand).
- Re-measure when the bundled .NET runtime changes (`DOTNET_VER` in build.sh): MonoMod writes the flag at a fixed
  offset of the MethodDesc.
