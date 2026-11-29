# UI.md: rules for interface work (Works' UI API and mods' UI)

Read this before adding or changing anything the player sees in the interface: a Works UI helper, a mod window, a
HUD part, a popup.

Mods do all of this through Works' `Ui` API. Short names like `wj`, `e4u` or `bnr` are the game's own classes under
their scrambled (obfuscated) names: they matter only for working on Works itself, and mods never use them.

## The rule: any resolution, any aspect ratio, any interface size

Players run UnderRail from 1280x720 to 8K, on 16:9, 21:9, 32:9 (5120x1440) and portrait screens, with the game's
three interface sizes (small, large, huge: separate hand-made layouts, atlases and bitmap fonts per tier, `wj`) and
with Works' interface scale and insets on top. A layout that looks right in the test size (2560x720, interface 1792
wide after insets) can be clipped, overlapping or tiny elsewhere.

- **Never hard-code pixel offsets or sizes for game controls.** Sizes come from the game's theme (`wj.a()`): its
  popup size (`h7`), button size (`h8`), text field height (`h8.d`), fonts (`gm`, text offset `gn`), frame textures
  (`f`, `b8`, `b9`). Place parts from measured sizes (`control.Size`, the font's `LineSpacing`/`MeasureString`), from
  the edges they belong to (e.g. buttons from the bottom-right corner, as the game does), never at fixed numbers.
- **Asking the player something: use `Ui.Ask` (text), `Ui.AskNumber` (a number), `Ui.Confirm` (yes/no) or
  `Ui.Choose` (buttons)**. They are the game's own popups, tested at 2560x720 and 5120x1440. Never build a window
  with a text box or buttons for a question. The table at the top of the
  [API reference](https://rhiyo.github.io/UnderRailWorks/api/) says what to use when.
- **Reuse the game's own windows and popups before building one.** Many exist and are already right for every size:
  - `e4u`: the save-name popup (text box, Save/Cancel, screen dimmed, Escape cancels). `Ui.Ask` is built on it.
  - `tg`: the split-stack popup (slider + number; no frame, plain-text buttons, as the game draws it). `Ui.AskNumber`.
  - `bnr`: the message box (title, word-wrapped text, a full-width row per button; size given in base units and
    scaled by the interface size, `wj.g4`). `Ui.Confirm` / `Ui.Choose` size it from the text with its own fonts.
  - `ec9`: the game's framed pane (base of its popups); `amm` the closable-with-result base.
  Find more with `grep -l 'new c68('` (text boxes) or by their button texts in the decompile.
- **Main menu windows**: a `Ui.Window` opened over the main menu hides the menu's buttons while it's open, as the
  game's own screens do (Works does it for every window); mods do nothing for it. A window that should leave the
  buttons up sets `KeepMainMenu = true`.
- **Centre and clamp against the live screen size** (`Ui.ScreenWidth` / `Ui.ScreenHeight`, or the HUD root's size;
  `Ui.KeepInside` clamps), at the moment of showing; never assume 1920x1080 or the test size.
- **Test at more than one size before calling it done**: at least a small screen with the Small interface (2560x720
  is Works' test size) and a large one with Huge (5120x1440), and look at a crop of the screenshot at full size.
  Switch the interface size in Options.
- Text: one line of the theme's font is `font.LineSpacing` tall; long text must wrap or the box must grow (measure).
- Keyboard: a popup with a text box gives the box the keyboard when it opens, and keeps it if something closing in the
  same moment takes it back (a conversation does; Works' popups handle this).

- **Move things only through `Ui.Move`** (or what uses it: `Ui.Add`, `UiDrag`, `Ui.KeepInside`, `Ui.Restore`, window
  drags). A world view (`a7m`: the world, the Global Map's map) works out its screen position only when resized; after
  a move, `Ui.Move` makes every world view inside the moved element work it out again. Setting a control's Location
  directly leaves its contents drawn (and clicked) at the old place. A live world view in a mod window:
  `Ui.WorldView` (it clips itself; the game's own clipping switch can't be set from Works).

## Sizes: design at Small, scale with Ui.S

- Mod text uses the interface size's own text font (C12sb Small, C16sb Large, C22sb Huge); Works' widgets pick it.
- **Lay text out with `Ui.LineHeight` and `Ui.TextWidth`**, never 16/18/20 px steps.
- **Give every other fixed size in Small's units through `Ui.S(n)`** (`Ui.Scale`: the game's own factor `wj.g4`: 1,
  1.5, 1.75). Window sizes, column positions, panel widths, offsets inside a part.
- Widgets measure themselves: `Ui.Label` (a line high), `Ui.List` (default rows), `UiRows` (rows as tall as the
  game's buttons; `rows.Bottom` to size the window), tooltips, sliders, choices, `HudText`, the abilities bar.
- Check at Small (2560x720) and at Huge (5120x1440).

## Known debt

- `Ui.Window` is the game's titled window (`a9t`: frame, title strip, font and close button of the interface size;
  at least as wide as its title, at least as tall as the frame's picture, else the frame draws above it). Mods still
  place their contents at fixed offsets from `Top`; check them at other interface sizes.
- (Done Nov 2026) Mod text follows the interface size: see "Sizes" above.