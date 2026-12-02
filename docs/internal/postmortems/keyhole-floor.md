# Post-mortem: the keyhole walking-floor bug (Nov 2026)

Wall Vision's keyhole (`mods/WallVision/ShowCovered.cs`, class `Keyhole`; it was UnderRailFixes' "Occluded
characters" then). How the bug was found, and the rules that came out of it. The keyhole itself is described in
[game-internals.md](../game-internals.md#world-drawing-wall-vision-the-keyhole). Moved here from AGENTS.md (Dec 2026); the
names below (`InFrontOfFeet`, `AlsoOnScreen`, `lastNear`) are as the code had them then.

**Symptom (as the player described it, accurately, from the start):** walking along a wall with a keyhole open, one
floor tile next to the character (first the one south-west of it, later the one it was walking onto) stayed dark or
occluded while moving and only showed properly once the character stopped. Its neighbours were fine. When something in
the code changed, the bad tile moved by exactly one tile.

**The actual causes (a chain, each fix exposing the next):**
1. A walking character is drawn on the tile it walks to, so later in the game's order than when standing. The wall
   piece on the row it's leaving is then drawn *before* it. The keyhole only cut scenery drawn after the target and
   that piece stayed solid. Fix: a piece drawn before the target counts as in front if its map depth (b0b.d X + Y)
   is at least the target's row (`Math.Floor`), and the split starts early, at the first such piece next to last
   frame's hole (`InFrontOfFeet`, `lastNear`).
2. With the split starting before the target, floor drawn between the split and the target lives only in the front
   picture. A cut piece drawn under it cut it away too, and "behind" (an end-of-frame redraw of floor) came out
   dark. Fix: every floor layer (and its tile's extras, `TileExtras`) is also drawn onto the screen at the moment
   the game draws it (`AlsoOnScreen`), and floor is never redrawn into behind. The hole then shows the game's own
   floor from the screen.
3. `AlsoOnScreen` was first gated on `Targets.Count > 0`. Floor drawn after an early split but before the target
   failed that, so the tile went pure black. The sampled colour (1,1,2) was the screen's clear colour, which means
   nothing was drawn there. Fix: no gate. (Screen draws also skip the depth test, `DepthStencilState.None`.)

**Why it took most of a night, and the rules that follow:**
- **I guessed instead of measuring.** Lighting, game visibility/fog of war, shaders, tile tints, blend formulas,
  "the game draws it darker", "it's normal, v1.0.7 does it too". Each guess got a build, the player tested it, and
  it was wrong. Four visibility hooks were added and removed again for nothing.
- **I dismissed the player's description.** It said "only while moving, at the hole's edge, moves one tile when you
  change things". That is draw order, not lighting. Several times I answered "it's the game's lighting/colour" and
  asked to leave it. Don't call something "the game" without proving it with the fix's switch off, on the same
  build.
- **What actually found it:**
  - a per-frame log of draw order: each layer's index vs the target's last layer vs the split index, plus map
    depth and whether it was cut;
  - pixel captures of the front picture, the screen before the composite, and the final screen, taken only on
    walking frames;
  - sampling the exact RGB of the bad pixels in the player's screenshot (pure clear colour = nothing drawn;
    darker = drawn wrong).
- **Rules:**
  - If a glitch depends on moving vs standing, log draw order first.
  - If something is black, sample the pixel before theorising.
  - Compare with v1.0.7 to *locate* a bug, never to dismiss it.
  - When the player says "it's not that", stop defending the theory.
  - Change one thing per build and say what each build is testing.
