# How the game is put together (what we learned)

Internal notes for working on Works itself, not for modders (mods use the API, never these names). Read the part you
need; the obfuscated names are from the game build below and can change with any game update (the
`works-game-update` skill).

**Built against UnderRail 1.3.1.2** (`dm9.d`, shown on the main menu; `FixVersion.ForGame` in src/Runtime/Version.cs),
Steam build 21973456 (Feb 2026), original `underrail.exe` MD5 `0046fd2c81955dff092f2cf00d1f60f8` (also the first line
of `tools/names/maps/names-1.3.1.2.tsv`).

## The stock game

- .NET 4 / XNA 4.0, 32-bit with LARGE_ADDRESS_AWARE. Obfuscated: types and members are names like `t1`, `efw`,
  `a`, `b`; they can change between game versions. Decompile with `ilspycmd` (into a scratch folder, never the repo).
  Readable stable names for every type and member: the name map (tools/names/README.md, `GameCode`).
- **The stock game under Proton runs on Wine Mono 11.x, which replaces XNA with FNA/FNA3D/SDL3.** On Windows it's
  Microsoft XNA. Works runs neither: it runs the game 64-bit on .NET 10 with our own FNA (below).
- Native DLLs it P/Invokes: `SteamHelper.dll` (9 functions, Styg's Steam wrapper; also `IsRunningOnWine`), user32.
- The launcher patches the game with Cecil (src/Installer/Installer.cs: the loader hook, the game object, the 64-bit
  layer; the hooks: [hooks.md](hooks.md)); every patch point is checked with `Expect(what, found, expected)` first, so
  a different game version fails before anything is written. Everything else is a Harmony patch (the engine fixes'
  in src/Runtime/EngineFixHooks.cs, made first), listed in `tools/smoketest/passthrough-patches.txt`.
- The game's own logger (`aa5`) only calls `Trace.WriteLine`. The stock game writes it nowhere in release builds;
  Works writes it into `UnderRailWorks.log` as `game`.

## Files the game writes (saves, config.dat)

**Every file the stock game can write must stay readable by the stock, unmodded game**: saves, config.dat, global.dat,
and anything else the stock game itself writes. (Works' own files, the logs and `config\` with `UnderRailWorks.ini`, are
not meant here.) Players uninstall, Steam restores files, and the files are shared between Windows, Proton and Works
(the same Documents folder).

- Works keeps its own state in its own files; config.dat keeps vanilla values (`ResolutionStore`: the resolution is in
  `UnderRailWorks.ini`, config.dat gets a value the stock game knows).
- Saves and config.dat are BinaryFormatter data whose type names include the assembly that wrote them; the game's
  binder (`dds` -> `e6e.av3` read / `e6e.av5` write) resolves them, and the stock one only understands
  `FNA`/`WineMono.FNA` names for Point, Vector2, Vector3, Color and Matrix. Key bindings (`Keys`, in config.dat and
  global.dat) are not among them. So anything that changes which assembly the game's types come from must write the
  stock XNA 4.0 names (`FnaMode.SavedName`, `WrittenAssembly`, `WrittenTypeName`).
- `chunk0.dat` still names our FNA as the *library* of types the binder names by code ("X" names): .NET writes that
  itself, the stock game does the same with `WineMono.FNA` under Proton, and the reader ignores it (checked: such a
  save loads in the stock game).
- Mods' data goes beside the save (`UnderRailWorks.json`, a section per mod), never into the game's own files
  (`SaveGuard` refuses a save holding a mod's object).
- Checked by `tools/savecheck/check-saves.sh [--play]` (every save the build writes loads in the stock game; release.sh
  runs it), `tools/smoketest/newstate.sh` (new state made on .NET 10) and `slots.sh`. After a change in this area,
  list the assembly names in the gzip'd data (`tools/savecheck/scan_names.py`).
- All gzip'd data (data\ files, saves' bulk storage chunks, config.dat, the world map) is read in `eoq`
  (`DeserializeFromBinaryFileCompressed`, `DeserializeFromBinaryCompressed`), from streams with bytes after the gzip
  member: a pooled buffer (`dh4.c`, rounded up to a power of two, stale contents) or the whole chunk. .NET Framework
  stops at the member's end; modern .NET reads on when those bytes start with 1F 8B, so the patching sends both to
  `FrameworkGZip.Open` (#8; src/Runtime/FrameworkGZip.cs). Writing is the game's own.

## Resolutions and settings

- `TimelapseVertigo.Common.Settings.DisplayResolution` enum (`r1024x768=5` ... `r3840x2160=200`, all < 1000).
  `efw`'s static ctor parses the names into `Dictionary<DisplayResolution, egd>` (`efw.m_a`); `efw.a()` lists,
  `efw.a(key)` looks up (stock throws on unknown keys).
- `egd`: `a` width, `b` height, `c` InterfaceElementSize2, `d` key, `e` System.Drawing.Point aspect, `f` Auto's
  UiSize, `g` largest allowed UiSize, `h` fixed zoom. Tiers by height: UiSize Huge > 1200, Small <= 800 or w < 1200,
  else Large; zoom 2 above 1440, 1.5 for 1080-1440, else 1. `egd.ToString` shows the ratio only if it reduces to <= 20:x.
- Our extra modes use synthetic keys `width << 16 | height` (in memory only).
- config.dat: 24-byte header + gzip'd BinaryFormatter. Video settings class `cnt` (keys `VS:R` resolution, `VS:D`
  mode, `VS:S` shader, `VS:M` sprite target mask...). `cnt`'s default ctor runs on every settings **copy**, so the
  resolution hook there is `ResolutionStore.Default`, and only the `VS:R` unbox in the deserializing ctor is `Load`.
- `ls.a()` **re-reads config.dat from disk**. Never call it per frame; the live settings are
  `bpo.GetService<cnk>().aq1()` (cnk is implemented by d6f).
- Options screen `t1`: tabs built once in `t1.h()`; per tab `s = page; rows...; f(); g();` (`s` current page,
  `u` tab control `dpg`, `t` dropdowns added last). Row builder `a(string label, euz control, euz, bool, bool, int,
  bool)`, heading `a(string)`, separator `a(bool)`, styled dropdown `CreateComboBoxFromEnum<T>`. Accept:
  `t1.a(object, b25)` -> `d()` (writes options) -> `cnk.arb(ls)` -> `d6f.a(ls)` applies; when resolution/UI size
  changed the game re-lays-out with `bl9.b(); bpo.GetService<ps>().anc();` (in game: new `ci3`, map kept).
- Keep/revert dialog: `bnr.a(esj size, eyp callback, title, text, null, defaultButton, Color?, Color?, ms, cpk[] buttons, owner, owner)`;
  `eyp.g0(string button)`; on timeout the default button is passed.
- Sprite Target Mask (`VS:M`): pixel hit-testing from mask files instead of GPU readbacks; the stock game only turns
  it on under Wine for fresh configs. Works turns it on for new configs (`ConfigDefaults`): without it the world's
  hover hit test read pixels back from the GPU (10-30 ms per update, lost key presses at 120 FPS). Keep it on.

## Works' engine fixes (from UnderRailFixes 1.x)

The fixes are in groups, each switched in `UnderRailWorks.ini` (Settings.cs) and shown in **Options -> Works**:

| Fix | ini | What |
|---|---|---|
| Resolution | `ResolutionFix`, `Width`, `Height`, `SaveScreenshots` | resolution list from the monitor's modes; resolution kept in the ini (default native), config.dat keeps a vanilla value; long dropdowns scroll; no odd aspect labels; save screenshots above 2048 px show the 1080p view instead of the stock top-left crop |
| Zoom | `ZoomFix`, `ZoomDefault`, `ZoomMin`, `ZoomMax` | zoom as a 1080p screen would need it for the same view (numbers match the stock 1080p indicator: start 150, 100-200), wider limits, steps scaled |
| Interface | `UiScaleFix`, `UiScale`, `UiInsetX`, `UiInsetY`, `BackgroundFit` | whole-UI scale (auto = whole multiples of the shorter side / 2160), insets that centre the UI while the world stays full-screen; menu backgrounds 0 = the game's crop, 1 = whole image, letterboxed |
| DPI | `DpiAware` | Windows only: per-monitor DPI awareness before the window exists |
| Window icon | `WindowIcon` | WM_SETICON with the exe's icon (resource 32512, 64 + 32 px): FNA's SDL window has none, and Wine's Wayland driver (unlike X11) doesn't fall back to the exe's icon |
| Frame rate | `FrameRateFix` (**default off**: not tested thoroughly), `MaxFps` | no fixed 60 Hz timestep (0) or a fixed one at MaxFps |

(1.x's "Occluded characters" is the Wall Vision mod now, with its settings in `config\WallVision.ini`.)

**How fixes are organised (keep to this when adding one):**
- Every group has one on/off switch in the ini (`ResolutionFix`, `UiScaleFix`, `ZoomFix`, `FrameRateFix`) that turns
  the whole group off: with it at 0 the game behaves as stock for everything in that group, whatever the group's other
  settings say.
- A group's other settings only apply while its switch is on, and are written under it in the ini.
- Any option that can be set in game can appear in Options -> Works, under its group's heading; the group is only
  shown while its switch is on. The switches themselves stay ini-only.
- If a setting's **meaning** changes, bump `FixSettings.Version` and add the key to `Reset` (Settings.cs): older ini
  files are then regenerated with current comments, other values kept, those keys reset.

## Drawing, input, layout

- One draw context `cp9` (SpriteBatch `Begin(..., PointClamp, ...)`), drawing calls through `ob` (`bc2` wraps
  SpriteBatch, `drl` = the world's `UrGenericSpriteBatchBase`, which builds its own pixel-to-clip `MatrixTransform`
  from the viewport and passes `TargetSize`).
- **The world batch's half-pixel offset** (found by lenom3242, Dec 2026, HalfPixelFixUnderRailWorks; checked in the
  IL): `UrGenericSpriteBatchBase<,>.b()` caches the projection in its field `f` whenever the viewport's size changes:
  `M11 = 2/W, M22 = -2/H, M41 = -1, M42 = 1`, then `M41 -= 1/W; M42 -= -1/H` (`ldflda Matrix.M41; dup; ldind.r4;
  ldloc; sub; stind.r4`), i.e. everything moved half a pixel up and left: Direct3D 9's pixel-centre convention. FNA's
  drivers (D3D11, OpenGL, SDL_GPU) put pixel centres at x + 0.5, FNA's own SpriteBatch has no offset (the interface),
  and MojoShader adds no correction to the game's shaders, which use `MatrixTransform` directly. So under Works the
  world was a pixel up and left of the interface, each sprite's top and left edge exactly on a pixel centre, and
  PointClamp sampling there could take the neighbouring atlas texel: thin lines along tiles, railings and props,
  depending on GPU and driver (the owner's AMD under Proton: lines on OpenGL only; an NVIDIA tester on Windows: on
  D3D11 too). `HalfPixelFix` (UiScale.cs) sets M41/M42 back to -1/1 at the `SetValue` (EngineFixHooks.Projection,
  which checks the stock code first). Everything Works and Wall Vision draw in the world goes through the same batch
  (`WorldView.BeginLikeWorld`), so it follows the setting; the 128 edge pixels a plain SpriteBatch mask differed by
  (WallVision, Dec 2 2026) were most likely this offset.
- **The world view is a UI control**: `mv : a7m : dnn : euz`, a child of the in-game surface `ci3` (`daj`), sized by
  `a2x.c(m_t)`. Screen shake moves it in `ci3.iv` (and resets it when `Location != Point.Zero`, every frame).
- UI screen size comes from `bef.k0()` (back buffer) / `bef.k4()` (requested), implemented by `tb`.
- Hit-testing is hierarchical (`euz.a(MouseState)`): children are only tried if the parent's `iz()` accepts;
  `daj.iz` accepts 0,0 + k4.
- `a7m.b(int,int)` (mouse -> floor tile) subtracts `at()` from the mouse but compares with tiles projected in screen
  coordinates (`m_b` includes `at()`): a stock bug that is harmless while the view is at 0,0.
- Cursor warps: `bso.abb(Point)` -> Win32 `SetCursorPos` (right-drag camera re-centres the cursor every frame).
- Menu backgrounds: `czo.a(esj size)` picks the concept art closest to the size's aspect (several ship), crops it
  from the top-left (`bg1.d`), places it at 0,0 (main menu `a8k`, options `t1`, `iw`, `c9v` pass k0).
- Popups dim the screen with `d0p.a(cp9, Color, Rectangle(0,0,k0), ...)` (Escape menu `cef`, `bnr`, `tg`, `e4u`, `pz`).
- Off-screen render targets exist (e.g. `by8` lights); the screenshot path renders the UI into a target with a
  screen-sized viewport. Hence UI mapping applies only while the viewport is back-buffer-sized.
- Interface sizes are hand-made per tier: atlases `gui/ui_s|l|h_gen1`, cursors `cursors_s|l|h`, bitmap fonts in
  `data/fonts`, ~330 lines of pixel layout per tier in `wj`. No continuous scale exists in the game.

## World drawing (Wall Vision, the keyhole)

- Wall Vision (`mods/WallVision/ShowCovered.cs`) draws on Works' world-drawing hooks (`WorldDrawHooks`, WorldDraw).
  Works runs only on our FNA, which doesn't enforce XNA's Reach profile: the 2048-pixel limits of 1.x's Microsoft XNA
  path no longer apply ([history-1x.md](history-1x.md)).
- Our drawing never leaves the game's state broken: batches go through `ShowCovered.BeginGame/EndGame/BeginOwn`
  so `CloseOpen` can end them, render targets/viewport/scissor are restored in `finally`, the keyhole always puts the
  screen back as the target (`Keyhole.Abort`), and any exception sets `ShowCovered.Broken` (off until restart, one log
  line).
- Cost: only scenery (not floors, not characters) counts as cover; every pass is limited to the creature's area;
  settings are re-read only when they change. Render targets: the fills/outlines' shared mask + work (2 screen-sized,
  PreserveContents), the keyhole's front picture (screen-sized) and its circle-sized snapshot/behind/mask. The
  keyhole's front pass only runs on frames where someone was covered the frame before, starting at the first such
  target.
- **The keyhole** (class `Keyhole` in ShowCovered.cs; the class comment has the details):
  - Targets: characters the game would outline (`ShowCovered.HasOutline`; stats alone took explosive barrels) with the
    Keyhole effect. Covered = standing scenery drawn after the target over its body, noted in `Draw` every frame
    (keyed by entity `bym.b`: a creature's `bym` is new every frame) and used the next frame; other frames cost nothing.
    Holes ease in/out over 0.2 s.
  - Split: the world pass continues into a front picture from the first layer after a covered target, or earlier, from
    the first standing piece in front of last frame's hole. "In front" = inside its circle and at least the target's
    square on both map axes (`b0b.d` X and Y, each against `Math.Floor` of the target's): a walking character is drawn
    after the wall piece on the square it's leaving. X + Y alone also took pieces diagonally beside it (a wall running
    south-west to north-east faded when walking along its front). Only scenery drawn after the target opens a hole.
    One screen-sized target (the code keeps a list of "tiles" from the XNA days; there is always one).
  - Floor after the split near last frame's holes goes onto the screen as the game draws it (no depth test), with its
    tile's extras, and only erases in the front picture (Cut blend): drawn normally into both, see-through floor
    (transition red) counted twice. It is never redrawn later. At WorldDone, per hole: cover = standing pieces in the
    circle in front of the target; behind = everything else in the circle since the split, redrawn in order with the
    tint it was drawn with; mask = cover silhouettes (x4, so soft edges count fully) x hole shape x fade; front = front
    x (1 - mask) + behind x mask (Cut, then Additive); then the front picture onto the screen.
  - **Tried and dropped, don't redo:** a hole-area-only front picture (seams, bands, notches, sliced walls,
    dark tiles); cutting scenery behind the target by sprite rectangles; chaining overlapping pieces to "fade as one"
    (bounding rectangles are coarse: walls far away faded); redrawing floor at the end of the frame (dark/black tiles);
    blending behind onto the screen under the front (dark ring); hooking the game's visibility checks (didn't matter);
    cutting only the pieces that overlap the character's pixels (half a wall cut, half solid: looked worse; keep the
    cut set coherent). See [postmortems/keyhole-floor.md](postmortems/keyhole-floor.md).
- `a7m`'s world pass: `iu(cp9, ...)` starts the world batch (`mv.iu`: `drl` with the lighting shader, LocaleOmniShader
  or the night-vision/camera ones; plain bc2 batch without Advanced shaders), then tiles in isometric order with the
  entities on them (`vp`), each layer through `a7m.a(cp9, a2f, bool shaderPass, bkx)` -> `a2f.f3` -> `chf.avw`. So
  whatever is drawn after a creature is in front of it. After the loop: `cp9.a()` (end), `SetRenderTarget(null)`,
  then `a7m.b(cp9)`: layers with their own shader (`a2f.u`, e.g. "Outline") collected in `a7m.x` and drawn after the
  world, which is why Tab outlines show through walls.
- `cp9`: `b` the plain SpriteBatch, `f` bc2 (wraps it), `g` an override batch (the world's drl while set); `b()` is
  `g ?? f`; `a()` ends the active one; `a(RasterizerState)` begins the plain one; `a(ob)` sets g.
- `a2f` (a layer): `m` where it is drawn (layout units), `c` its part of the texture, `d` its texture source (`chf`;
  `by8` = a layered character composited into a cached render target, rebuilt on demand, `e4m` = a plain sprite),
  `e` tint, `i` rotation, `k` flip, `n` its owner `bym` (`n.b` the entity), `a` its id ("SHD" shadow, "marker",
  "shield"...), `q` the fade flag (`f6.f4` multiplies by Unobscuration alpha), `u` shader name, `v` shader params
  ("OutlineColor"). `a2f.f5` copies drop `u`/`v`/`n`.
- Entities `b0b`: `f` IsFloor, `g` IsGround (drawn in the same order as everything else: many floor tiles around a
  character come **after** it). Walls, props and creatures are all `c5x`; characters are the ones with the `amc`
  aspect (`amc.aa()` -> `efk`). `c5x.IsPlayer`. Attitude: `efk.a(cnk.aqu().ac(), asp.a)` -> `h`: a hostile (red),
  b unfriendly (orange), c neutral (grey), d friendly (green), e ally (blue) (`adi.ae`); `efk.Passive`.
- Creature outlines (`eg0`, the method with ldstr "Outline"): built only when the view takes input (`mv.w`, off during
  zone transitions), Character Outlines isn't Never, and (combat + Always in combat) or hovered or Tab / reverse
  highlight held; colour (from eg0): gold for the player's character (data `e3q`), white for the hovered or targeted
  one, sandy brown for passive ones, `adi.ae[attitude]` otherwise (Works: `Entities.OutlineColor`). The layer goes into
  the creature's `bym` with `bym.a(a2f)`.
- The world view's zoom: `dnn.y` (a field that shares its name). Unobscuration alpha: `cnk.aq1().b().i()`.
- Render targets: `by8` caches save and restore the current target and restart the world batch with `iu` (the
  keyhole switches to its front picture the same way). **FNA clears a RenderTargetUsage.DiscardContents target
  whenever it is set again**: anything switched away from and back to must be PreserveContents.

## Options window (t1)

- Rows: `a(label, control, extra, centre, wide, offset, tag)` (dropdown rows use wide labels: control at 2.5 x the label
  width, else 1 x); heading `a(string)`; separator `a(bool)`; slider `a(key, label, value 0-1, min, max, small, large,
  percent, changed, text, wide)` into `t1.a9[key]` (`oz`, `l()` value, `e(int)` set, `f(handler)` changed); tick box
  `b(bool)` -> `cao` (`Checked`); button style `static a(dak, wj)`; `dak.c(handler)` click, `e4z.j(button)` its sound.
  A new column starts when a row passes the page bottom (`r + h > s.Size.d - m_d`), so our page is made tall while
  building. Cancel is `t1.ac`, Accept `t1.ab`, both laid over the tab area's bottom.
- Dropdown `aw9`: `a()` opens (rows `zt` below its header), `b()` closes; header = its `dak` field (child at 0,0).
  Controls draw in their parent's list order (`euz.p`, guarded by `euz.q`); text labels `avo`/`d7w` (`d7w.g()` font
  name; fonts via `dr3.a().GetResource<SpriteFont>(name)`).

## Timing

- The game never sets `IsFixedTimeStep`/`TargetElapsedTime`, so XNA's default fixed 1/60 s caps it at 60 FPS. Its
  systems take elapsed time from `GameTime` (passed down via `e6d`; e.g. `d6f.d1` -> `es6` world ticks), nothing reads
  `TargetElapsedTime`, and in game it plays at normal speed at 240 FPS (frame-counting logic would have run 4x fast), so a
  variable timestep is safe. Not yet tried: a 30 FPS cap (would show frame-bound logic as half speed).
- VSync is the game's option `VS:V` -> `GraphicsDeviceManager.SynchronizeWithVerticalRetrace` (`tb.k7`).
- When input or timing looks wrong, measure update times first (UnderRailWorks.md, "Lost key presses at 120 FPS"), and
  try the player's config (`launch.sh --config`).

## Zoom

- `dka.b` (per frame) sets the camera limits: `ud(1f)` min, `uf(2f)` and `uf(3f)` when the view is wider than 1920.
  Camera `a3u`: `h` zoom, `d` min, `e` max; `uq` clamps.
- Current zoom stored in `d6f` (`aq8` get, `aq9` set, `ar1(float, bool)`), started from `egd.h`.
- Indicator: `b5r` shows `aq8() * 100 + "%"`. SHIFT+wheel: `mv` calls `an9().uo(notches * e.b)` with `e.b = 0.25`
  (set by ci3); buttons: `ci3` `aq9(aq8() -/+ 0.25f)`. Stock 1080p: starts 150%, 100-200%, 25 per step.
- The visible tile range accounts for zoom (`a7m`: Size / (tile * 2 * zoom)), so zooming out below 1x just draws more.

## The 64-bit game on FNA (FnaMode, Patch64)

Microsoft XNA is 32-bit only, so the launcher points underrail.exe (Cecil `ToFna`) at our `FNA.dll` (FNA 26.08, the
version Wine Mono 11.3 ships, built by `tools/fetch-fna.sh`). The same files run on Windows and under Proton (Wine
Mono's own XNA remapping is never used). `FnaMode.Startup` adds `x64\` to the DLL search path and asks for FNA3D's
D3D11 driver unless the player set `FNA3D_FORCE_DRIVER` (the SDL_GPU flicker, FNA3D#274). The hooks are in [hooks.md](hooks.md).

- **How FNA3D picks its driver** (FNA 26.08's FNA3D, `FNA3D_PrepareWindowAttributes`, run when FNA makes the window):
  `SDL_GetHint("FNA3D_FORCE_DRIVER")`, else the first driver that works in the order SDLGPU, D3D11, OpenGL. SDL3
  (`SDL_GetHint`) answers from **its own copy of the environment**, made once at SDL's first environment use
  (`SDL_InitMainThread` in `SDL_Init`, or any earlier `SDL_GetHint`/`SDL_SetHint`/`SDL_getenv`; on Windows from
  `GetEnvironmentStringsW`, under Wine too since `SDL3.dll` is the Windows build); a variable set in the process after
  that copy is invisible to SDL. A hint set through SDL counts when the copy has no such variable (an `OVERRIDE` hint
  always). FNA's `-gldevice:<driver>` launch option sets an override hint (FNAPlatform's static constructor, from `LaunchParameters`; Works then sets nothing and logs `requested <driver> (launch option -gldevice)`). So `FnaMode.ForceDriver` sets the
  variable **and** `SDL_SetHintWithPriority(..., NORMAL)` (a player's variable still wins), before anything in the
  process has called SDL (Main's first line), and logs what SDL then reports.
- **FNA's log** (`FNALoggerEXT.LogInfo/LogWarn/LogError`, default Console.WriteLine, which goes nowhere) is set to
  Works' log with the prefix `fna: ` in `FnaMode.Startup`, before FNA's platform starts and hooks FNA3D's log. FNA3D's
  D3D11 and OpenGL drivers log `FNA3D Driver: <name>` (and D3D11 `D3D11 Adapter: <GPU>`) when the device is made;
  **its SDL_GPU driver logs no driver line**. On the first frame (Ui's update hook) `FnaMode.Ready` logs
  `graphics: FNA3D driver ...; requested ...` with the SDL hint and the loaded `SDL3.dll`/`FNA3D.dll` files, a
  warning when the driver isn't the one requested. `tools/smoketest/nomods.sh` checks both lines.

- **32-bit flags:** the patched game has 32BITREQUIRED cleared (Cecil); the game's `sfmlnet-audio-2.dll` /
  `sfmlnet-window-2.dll` get the CLI header flag bytes flipped in place (`ClearClr32Bit`; strong names aren't checked)
  and are written into `UnderRailWorks.cache`, never over the game's own.
- **Music:** SFML is only used for streamed music (`bxt`: Music ctor/Loop/Volume/Pitch/Status/Play/Stop/Dispose, 10
  calls). The patch turns bxt's Music field into object and sends the calls to `FixMusic` (Music.cs): `OggMusic` =
  NVorbis 0.8.6 (Ms-PL, no deps; fetched by build.sh, hash-checked) decoding the `.ogg` into XNA
  `DynamicSoundEffectInstance`. **Trap:** UnderRail's `Update` never calls the base `Game.Update`, so FNA's
  `FrameworkDispatcher.Update` never runs: no `BufferNeeded`, and `PendingBufferCount` never drops (FNA only collects
  finished buffers in the instance's internal `Update()`). A background thread calls that internal `Update()` by
  reflection and keeps ~3 x 0.1 s buffers queued. Sound effects are unaffected (fire-and-forget).
- **Steam:** the game's 32-bit `SteamHelper.dll`/`steam_api.dll` can't load in 64-bit and `steam_api64.dll` may only
  be redistributed by Steamworks partners, so `SteamBridge` sends the 9 `SteamHelper_*` calls (11 call sites, incl. 2
  in `tb.Initialize`) to `UnderRailWorks\UnderrailSteamHost.exe`, a 32-bit helper process loading the game's own
  SteamHelper.dll, over stdin/stdout. It must stay out of the game folder (the stand-in `mscoree.dll` would be its
  mscoree there: [install-method.md](install-method.md)). `IsRunningOnWine`/`IsOnSteamDeck` aren't exported by the
  game's SteamHelper.dll (EntryPointNotFound, which the stock game treats as false too); they're cached. No helper is
  restarted after `ShutdownSteam`. Each reply is waited for 3 s (InitSteam/GalaxyInit 15 s): the calls come from the
  game's thread, so a hanging helper is ended and the session goes on without one. A helper that ends without ever
  answering isn't started again; one that answered and then ended is, up to 3 starts (tools/smoketest/layout.sh).
  The Steam check with Steam itself: tools/smoketest/steam.sh.
- **GOG:** one exe for both stores; `enu` registers the Galaxy manager `axn` (`acv`) if `Galaxy.dll` exists.
  GalaxyCSharp.dll is AnyCPU but its natives (`Galaxy.dll`, `GalaxyCSharpGlue.dll`) are 32-bit, so in 64-bit `axn`
  would fail to init (caught; retried every 5 min) and GOG achievements wouldn't unlock. The patch creates
  `GalaxyBridge` instead, which sends `Galaxy*` commands to the helper; the helper runs Galaxy like `axn` (sign-in,
  stats retrieved before any change, Store after each) on one thread that calls `ProcessData` every 20 ms. The game's
  Galaxy client ID/secret are read at run time from the first two `ldstr`s in `axn.sv` and passed over the pipe
  (redacted in the log). **Never copy the game's credentials into this repo.** Tested: the strings are found (17-digit
  ID, 64-hex secret), and the helper without Galaxy answers errors/0 and exits cleanly. Not tested on a GOG copy.
- **The window:** `tb` casts `Control.FromHandle(Window.Handle)` to a WinForms Form (4 places); FNA's window is an SDL
  window, so those go to `FnaWindow.*`, and `FnaWindow.Hwnd` (end of `tb.lg()`) gives `bso` an HWND for ClientToScreen.

## Linux / Proton notes (not part of Works)

- Advanced shader tiles flicker black on FNA3D's SDLGPU (Vulkan) and OpenGL backends; `FNA3D_FORCE_DRIVER=D3D11`
  fixes it (Works asks for D3D11: "How FNA3D picks its driver" above). Reported upstream: https://github.com/FNA-XNA/FNA3D/issues/274
- On GE-Proton the stock 32-bit game can hang on exit in `winepulse.so: pulse_stop` (GE's proton-ds5-haptic patches
  change winepulse); official Proton and Proton-CachyOS exit fine. Workaround on GE (confirmed):
  `WINEDLLOVERRIDES="winepulse.drv=d"`. Not seen with Works' 64-bit game.
