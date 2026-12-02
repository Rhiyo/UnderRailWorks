# The UnderRailWorks logo

Original artwork made for this project (no game art; UnderRail's own art and icon are Styg's and are never shipped).
Licensed with the repository (MIT, LICENSE).

| File | What | Used by |
|---|---|---|
| `make-logo.py` | draws `logo.svg` and `logo-small.svg`: a gear ring with a railway track bent into a W (Python 3, no packages) | run it after changing the shape |
| `logo.svg` | the logo, the source of everything else | the docs site (a copy: `docs/assets/logo.svg`) |
| `logo-small.svg` | the same without the sleepers and with thicker rails, for 32 px and smaller | the 16 and 32 px pictures in `logo.ico` |
| `logo.ico` | 16, 32, 48, 64, 128, 256 px | the icon of Works' own programs (the launcher: `src/Launcher/UnderRailLauncher.csproj`; the patcher and the Steam helper: `src/Release/program.rc`); the docs site's favicon (a copy: `docs/assets/favicon.ico`) |
| `logo-256.png` | 256 x 256 | the UnderRailWorks package's icon on Thunderstore (`tools/thunderstore/package.sh`); shipped as `UnderRailWorks\logo.png` (build.sh), the logo the Mods screen shows for a mod without one of its own |
| `logo-512.png` | 512 x 512 | wherever a site asks for a larger picture |
| `social-preview.png` | 1280 x 640 | the top of README.md; GitHub's social preview (set by the maintainer in the repository's settings) |
| `social.svg` | the social preview's source | its text is set in Fira Sans (SIL Open Font License), which must be installed to render it |

The game's window keeps the game's own icon (`src/Runtime/WindowIcon.cs` reads it from the player's game file): the
game is Styg's. Only Works' own programs carry this logo, and inside the game only Works' Mods screen, as the
stand-in for a mod that has no logo of its own.

## Making the pictures again

After `python3 make-logo.py` (or changing the SVGs by hand) (needs `rsvg-convert` from librsvg and ImageMagick's `magick`), in this
folder:

```bash
rsvg-convert -w 256 -h 256 logo.svg -o logo-256.png
rsvg-convert -w 512 -h 512 logo.svg -o logo-512.png
for s in 16 32;          do rsvg-convert -w $s -h $s logo-small.svg -o /tmp/logo-$s.png; done
for s in 48 64 128 256;  do rsvg-convert -w $s -h $s logo.svg       -o /tmp/logo-$s.png; done
magick /tmp/logo-16.png /tmp/logo-32.png /tmp/logo-48.png /tmp/logo-64.png /tmp/logo-128.png /tmp/logo-256.png logo.ico
rsvg-convert -w 1280 -h 640 social.svg -o social-preview.png      # Fira Sans installed
cp logo.svg ../../docs/assets/logo.svg; cp logo.ico ../../docs/assets/favicon.ico   # the docs site's copies (build.sh checks them)
```
