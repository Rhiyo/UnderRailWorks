# Wall Vision: notes for whoever works on it next (person or AI)

What the code doesn't say. The long history (the keyhole, its walking-floor bug and how it was found) is in
docs/internal/game-internals.md ("World drawing (Wall Vision, the keyhole)") and
docs/internal/postmortems/keyhole-floor.md; read them before touching the keyhole.

- **Draw nothing for a character the game doesn't draw.** Cutscenes hide the player by setting its body's opacity to 0
  (`Character.Opacity`, the game's `c5x.ae` with the "hidePlayer" flag); the effects are off for opacity <= 0.01
  (measured in a new game's intro: an outline was drawn on the desk the hidden player stood behind).
- **Measure, don't guess.** Rendering bugs: log draw order, sample the pixels, compare with the switch off on the same
  build; trust the player's description ("only while moving" means draw order, not lighting).
- **Cut whole pieces, not pixels**: per-piece pixel cuts split walls and looked worse; keep the cut set coherent.
- Follows the game's Character Outlines option: nothing with "Never".
- **Masks and copies of what the world pass drew use the world pass's batch** (`WorldView.BeginLikeWorld`), never a
  plain batch: a plain batch puts sprite edges up to a pixel off. Measured twice: the keyhole's mask (a wall's top
  row stayed solid) and the fills/outlines mask (128 of 1,827 mask pixels differed along the edges, no whole-pixel shift better; 0 after the change). `KeyholeDebug=1` repeats that measurement once per session
  ("fillmask:" in the log, both pictures in `drawdumps\`); drawing.sh checks it stays 0. Outlines themselves are drawn
  as the game's shader pass draws them (its own batch and Outline effect), which is right for them.
- Debugging: `works.drawtrace` shows each keyhole layer's cut / kept decision (WorldDraw.Trace); `KeyholeDebug=2` saves
  the keyhole's pictures once (WorldDraw.SavePicture).
