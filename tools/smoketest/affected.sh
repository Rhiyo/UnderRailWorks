#!/usr/bin/env bash
# Which smoke scripts a change needs: one line per script with the reason (the changed file and what in it pulled the
# script in), offline checks as "(no game run)" lines, "no game run needed" when nothing needs a game. Run only what it
# prints (the works-test skill: "Which tests"). No game is started; needs git and Python 3, and build/test-map.txt
# from ./build.sh (the API map; without it src/Runtime changes fall back to smoke.sh).
#   tools/smoketest/affected.sh                  the working tree and staged changes against HEAD (untracked files too)
#   tools/smoketest/affected.sh <ref>            everything since <ref>, the working tree included (a feature's diff:
#                                                its branch point, e.g. main or $(git merge-base main HEAD))
#   tools/smoketest/affected.sh <a>..<b>         a range; <hash>^! for one commit
#   tools/smoketest/affected.sh --since-release  since the last release tag (v1.2.3; dev builds' tags don't count)
#   tools/smoketest/affected.sh --release        the release gate: what is committed since the last release, plus the
#                                                fixed core (smoke.sh, nomods.sh, passthrough.sh, check-release.sh,
#                                                check-saves.sh --play); Co-op scripts only when mods/Coop or API that
#                                                Co-op's code uses changed (Co-op isn't released)
#     --from <ref>     with --since-release / --release: count from <ref> instead of the last release tag
#     --names          only the script names, one per line (release.sh reads this)
#     --members        instead of scripts: "member <key>" for each public API member the changed src/Runtime lines
#                      serve and "file <path>" for each changed file (tools/smoketest/examples.sh --since reads it)
# How files map to scripts: tools/smoketest/affected.map (hand-written, first match wins) and, for src/Runtime,
# build/test-map.txt (which API members each script's run reaches; tools/apicheck/ApiUse.cs). A file neither knows
# falls back to smoke.sh with a "# gap:" line: add it to affected.map.
exec python3 "$(cd "$(dirname "$0")" && pwd)/affected.py" "$@"
