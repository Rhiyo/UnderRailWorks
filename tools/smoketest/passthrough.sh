#!/usr/bin/env bash
# With Works installed and no mods, the game's logic is the stock game's: every patch Works makes is a pass-through
# while no mod uses its API (or a listed, intended change). Two checks:
# 1. The patch inventory: Works lists its Harmony patches at the first main menu (PatchInventory.cs, Log=debug:
#    "patch: <kind> <method> <- <patch>"), and the probe lists them again at the end of the session (patches made later
#    in a game). Both must be exactly the reviewed list tools/smoketest/passthrough-patches.txt (one line per patch,
#    with the reason it doesn't change the game). A new or changed patch fails until it is reviewed and listed.
# 2. Behaviour: the same scripted session on the same save, with only the probe mod (tools/testmods/PassProbe: a plain
#    Harmony mod that drives itself, reads through Works' API and seeds the game's static Random fields before each
#    step) writing what the game computed: characters' stats, skills and feats; XP per level; item values; a stock
#    dialog's outline; an NPC's rolled loot; a merchant's stock after a restock (bigbret) and its prices; stock status
#    effects ticked by the game's own loops (3 turns, 8 x 5 s); a stock recipe crafted (caltrops). Run twice with
#    Works' patches (the dumps must be identical: determinism), then once with UNDERRAILWORKS_TEST_NOPATCHES=1 (test
#    copies only: Works makes no Harmony patch; what stays is the launcher's Cecil layer, which the stock game needs
#    to run under Works at all, and CoreCompat's BinaryFormatter patch). The dumps must be identical.
# Usage: tools/smoketest/passthrough.sh   (after ./build.sh)
#   SAVE=<save>   the player's save to load (from .env)
#   PARALLEL=1    the three runs at once (three games; only when nothing else runs)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/passthrough}"; need_save
LIST="$HERE/passthrough-patches.txt"
[ -d "$DIST" ] && [ -d "$MODS/PassProbe" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
mkdir -p "$WORK"

# One session: <tag> [env...]. Its copy in $WORK/<tag>, run name pt-<tag>; results $WORK/<tag>.dump / .patches.
session() {
    local tag=$1; shift
    (
        export TEST_GAME="$WORK/$tag/game" RUN="pt-$tag"
        . "$SKILL/common.sh" >/dev/null 2>&1
        timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
        gamecopy "$TEST_GAME" >/dev/null || exit 1
        rm -rf "$TEST_GAME/Mods"/*; cp -r "$MODS/PassProbe" "$TEST_GAME/Mods/"
        echo "$SAVE" > "$TEST_GAME/Mods/PassProbe/save.txt"
        local log="$TEST_GAME/UnderRailWorks/UnderRailWorks.log" n=0
        env "$@" timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
        until grep -qE "probe: done|probe: no game" "$log" 2>/dev/null || [ $n -ge 300 ]; do sleep 2; n=$((n+2)); done
        timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
        cp "$TEST_GAME/Mods/PassProbe/dump.txt" "$WORK/$tag.dump" 2>/dev/null || : > "$WORK/$tag.dump"
        grep -oE 'patch: (prefix|postfix|transpiler|finalizer) .*' "$log" | tr -d '\r' | LC_ALL=C sort -u > "$WORK/$tag.patches"
        cp "$log" "$WORK/$tag.log"
    )
}
rm -f "$WORK"/*.dump "$WORK"/*.patches
if [ "${PARALLEL:-0}" = 1 ]; then
    session with1 & session with2 & session without UNDERRAILWORKS_TEST_NOPATCHES=1 & wait
else
    session with1; session with2; session without UNDERRAILWORKS_TEST_NOPATCHES=1
fi

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
body() { sed '/^== patches at the end/,$d' "$1"; }
listed() { grep -vE '^\s*(#|$)' "$LIST" | sed 's/ *|.*$//' | sed 's/^/patch: /' | LC_ALL=C sort -u; }
end_patches() { sed -n '/^== patches at the end/,$p' "$1" | grep '^patch: ' | LC_ALL=C sort -u; }
cmp_list() {     # <what> <file of patch lines>
    local d; d="$(diff <(listed) <(LC_ALL=C sort -u "$2"))"
    if [ -z "$d" ] && [ -s "$2" ]; then ok; else bad "$1 differ from passthrough-patches.txt (< listed only, > made only):"; echo "$d" | grep '^[<>]' | head -40; fi
}

[ -s "$WORK/with1.dump" ] && [ -s "$WORK/with2.dump" ] && [ -s "$WORK/without.dump" ] && ok || bad "a session wrote no dump (logs: $WORK/*.log)"
grep -q 'test: UNDERRAILWORKS_TEST_NOPATCHES=1' "$WORK/without.log" 2>/dev/null && ok || bad "the run without patches didn't switch them off"
grep -q 'patch: ' "$WORK/without.log" && bad "the run without patches listed patches" || ok
cmp_list "the patches at the main menu" "$WORK/with1.patches"
end_patches "$WORK/with1.dump" > "$WORK/with1.endpatches"; cmp_list "the patches at the end of the session" "$WORK/with1.endpatches"
# Without: only what stays (CoreCompat's BinaryFormatter patch, made at startup outside UiHooks).
d="$(diff <(listed | grep ' <- CoreCompat\.') <(end_patches "$WORK/without.dump"))"
[ -z "$d" ] && ok || bad "the run without patches had other patches than CoreCompat's: $(echo "$d" | head -3)"
grep -q '^error' "$WORK/with1.dump" "$WORK/without.dump" && bad "the probe failed: $(grep -h -m2 '^error' "$WORK"/with1.dump "$WORK"/without.dump | cut -c1-200)" || ok
for s in characters "xp per level" items dialogs loot store "status effects" crafting; do grep -q "^== $s" "$WORK/with1.dump" && ok || bad "no $s section"; done
if diff <(body "$WORK/with1.dump") <(body "$WORK/with2.dump") > "$WORK/determinism.diff"; then ok; echo "determinism: the two runs with patches are identical ($(body "$WORK/with1.dump" | wc -l) lines)"
else bad "determinism: the two runs with patches differ ($WORK/determinism.diff):"; head -20 "$WORK/determinism.diff"; fi
if diff <(body "$WORK/with1.dump") <(body "$WORK/without.dump") > "$WORK/passthrough.diff"; then ok; echo "pass-through: with and without Works' patches identical"
else bad "with and without Works' patches differ ($WORK/passthrough.diff):"; head -30 "$WORK/passthrough.diff"; fi
echo "pass-through test: $pass passed, $fail failed (dumps: $WORK/*.dump, logs: $WORK/*.log)"
[ $fail = 0 ]
