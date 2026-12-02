# Interface rules

Anything your mod shows the player (a window, a HUD part, a popup, a line of text) must work for every player:
UnderRail runs from 1280x720 to 8K, on 16:9, 21:9, 32:9 and portrait screens, with the game's three interface sizes
(Small, Large, Huge: separate hand-made layouts and fonts) and with Works' interface scale and insets on top. A layout
that looks right on your screen can be clipped, overlapping or tiny on someone else's. These are the rules that keep
it right; Works' `Ui` API is built around them.

## Ask with the game's own popups

To ask the player something, use the game's own popups. They are already right at every size, keyboard and screen dim
included:

| You want | Use | The game's window |
|---|---|---|
| a line of text (a name) | `Ui.Ask` | the save-name popup |
| a number in a range (how many) | `Ui.AskNumber` | the split-stack popup |
| yes or no | `Ui.Confirm` | the message box |
| one of a few answers | `Ui.Choose` | the message box |
| a choice in a conversation | `Dialogs.Add` / `Dialogs.Patch` | the dialog window |
| a short message over a character | `Notify.Over` / `Notify.OverPlayer` | floating text |

Never build your own window with a text box and buttons for a question. For a panel that stays open (a list, a
ledger), `Ui.Window` with `UiRows` or `Ui.List` gives the game's titled window.

## Sizes: design at Small, scale with `Ui.S`

- **Never hard-code pixel sizes or offsets.** Place parts from measured sizes (an element's `Size`, `Ui.TextWidth`)
  and from the edges they belong to (buttons from the bottom-right corner, as the game does).
- **Lay text out with `Ui.LineHeight` and `Ui.TextWidth`**, never 16/18/20 px steps. Long text wraps, or the box grows
  to fit it. Works' widgets use the interface size's own font.
- **Give every other fixed size in Small's units through `Ui.S(n)`**: window sizes, column positions, panel widths,
  offsets inside a part. `Ui.Scale` is the factor (1 for Small, 1.5 for Large, 1.75 for Huge).
- Widgets measure themselves: `Ui.Label` (a line high), `Ui.List`, `UiRows` (rows as tall as the game's buttons;
  `rows.Bottom` sizes the window), tooltips, sliders, choices, `HudText`.

## Place and move through Works

- **Centre and clamp against the live screen size** (`Ui.ScreenWidth`, `Ui.ScreenHeight`, or the HUD root's size;
  `Ui.KeepInside` clamps) at the moment you show something; never assume 1920x1080.
- **Move things only through `Ui.Move`** (or what uses it: `Ui.Add`, `UiDrag`, `Ui.Draggable`, `Ui.KeepInside`,
  `Ui.Restore`, window drags). For a panel or window the player drags, use `Ui.Draggable(element)`: it drags by the
  title bar (or `Handle`), keeps it reachable inside its parent and brings it to the front. Setting an element's position another way leaves the contents of a world view inside it (the world, the
  Global Map) drawn and clicked at the old place. A live view of the world in your window: `Ui.WorldView`.
- A `Ui.Window` opened over the main menu hides the menu's buttons while it's open, as the game's own screens do. A
  window that should leave them up sets `KeepMainMenu = true`.
- `Ui.Window`'s title bar is the game's, sized for the interface size; what you put inside is placed from `Top`. Check
  it at another interface size.

## Test at more than one size

Before calling it done, look at it on a small screen with the Small interface and on a large one with Huge (switch
the interface size in **Options**; Works' own tests use 2560x720 and 5120x1440), and look at a crop of the screenshot
at full size. Your mod's interface code is in the [API reference](api/index.md) under "Interface", with examples in
the [Cookbook](Cookbook.md).
