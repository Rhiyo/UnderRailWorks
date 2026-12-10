#!/usr/bin/env bash
# Co-op test: barter from a conversation a joiner started, and a joiner leaving or dropping in the middle of things
# (as coop-shop.sh: two game copies, headless, without Steam; the host and the joiner, Mira, in a co-op save).
# 1. The host spawns a trader (wt.merchant) who talks as Big Bret (wt.dialogof Trader characters\bigbret1: the game's
#    own dialog, whose "Barter" answer runs the game's start-bartering action; Dialogs.Override, Dialogs.StartOwn). The
#    joiner starts the conversation (coop.talk); the host answers until the Barter answer and picks it: the
#    conversation ends for everyone and the shop opens for everyone; the joiner trades from their own bag.
# 2. The joiner's game is killed with the shop open (a drop): their window no longer counts, the shop is over when the
#    host closes theirs. The same player comes back.
# 3. The joiner starts a conversation, suggests an answer and leaves (coop.leave): the conversation stays with the
#    host, the vote is gone, the host answers and it ends; the leaver's own views are closed. They join again from
#    their main menu and their orders go through (nothing left "in a conversation"). Waylon is in another room, out
#    of the host's sight: the world is drawn on both screens in the conversation (the fog of war off: CoopGame.SetFogOfWar; its pixels
#    sampled), and after it the host's view is back on their character (CoopGame.InSight, Camera.CenterOn).
#   tools/smoketest/coop-talkshop.sh            (after ./build.sh; SHOTS=<folder>: screenshots of both games)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/cooptalkshop}"; need_save
PORT=27692     # its own (co-op scripts can run at once); not Co-op's default 27650, so a real game here is never joined
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=ctalkh "$@"; }
j() { TEST_GAME="$JOIN" RUN=ctalkj "$@"; }
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
# waitcount <file> <regex> <count> [seconds]: until that many lines match.
waitcount() { local n=0; until [ "$(grep -cE "$2" "$1" 2>/dev/null)" -ge "$3" ] || [ $n -ge ${4:-60} ]; do sleep 1; n=$((n+1)); done; }
shot() { [ -n "${SHOTS:-}" ] && { mkdir -p "$SHOTS"; h "$SKILL/shot.sh" "$SHOTS/$1-host.png" >/dev/null 2>&1; j "$SKILL/shot.sh" "$SHOTS/$1-join.png" >/dev/null 2>&1; }; return 0; }
gamecopy "$HOST" || exit 1; gamecopy "$JOIN" || exit 1
HL="$HOST/UnderRailWorks/UnderRailWorks.log" JL="$JOIN/UnderRailWorks/UnderRailWorks.log"
HA="$HOST/Mods/WorksTest/autorun.txt" JA="$JOIN/Mods/WorksTest/autorun.txt"

coophost ctalkh     # the host at its menu, hosting the save with Mira (gamecopy.sh)
printf 'wait 3\nworks.var wt_god true\n' > "$HA"
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\nwait 15\ncoop.pick 1\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitfor "$HL" "tester will play Mira" 90; sleep 2
printf 'coop.start\n' > "$HOST/Mods/WorksTest/menurun.txt"; waitfor "$HL" "tester is in the world" 120; sleep 5
h "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1; j "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1

# --- 1. Barter from a conversation the joiner started ---
printf 'wt.merchant\nwait 2\nwt.giveto Mira currency\\StygianCoin 500\nwt.giveto asd currency\\StygianCoin 500\nwt.dialogof Trader characters\\bigbret1\nwt.choices Waylon\n' > "$HA"
waitfor "$HL" "console: wt.choices Waylon ->" 30; sleep 6     # (the joiner's sheet with the charons follows within seconds)
printf 'coop.talk Trader\n' > "$JA"; waitfor "$HL" "WorksTest: line: " 20; sleep 2
shot 1-conversation
# The host answers: the Barter answer when the line has one (its number from the logged line), else answer 1 (which
# lines come first depends on the save's story: a first meeting has one line before the answers with Barter).
for i in 1 2 3 4 5 6; do
    n=$(grep -c "WorksTest: line: " "$HL")
    k=$(grep "WorksTest: line: " "$HL" | tail -1 | sed 's/.* answers: //' | tr '|' '\n' | grep -m1 "Barter" | sed 's/^ *\([0-9]*\):.*/\1/')
    [ -n "$k" ] && { printf 'coop.suggest %s\n' "$k" > "$JA"; waitfor "$HL" "tester suggests answer $k" 10; shot 2-barter-answer; }
    h timeout 20 "$SKILL/inp.sh" focus key "$(printf '0x%x' $((0x30 + ${k:-1})))" >/dev/null 2>&1
    [ -n "$k" ] && break
    waitcount "$HL" "WorksTest: line: " $((n + 1)) 10; sleep 1
done
waitfor "$HL" "shop with Trader opened for everyone" 20; waitfor "$JL" "Coop: shop open: Trader" 20; sleep 2
shot 3-shop
# The joiner buys the first item and pays 100, from their own bag.
printf 'works.tradebuy *\nworks.tradeoffer currency.sc 100\nwait 1\nworks.tradeaccept\n' > "$JA"; waitfor "$HL" "tester traded with Trader" 20; sleep 3
printf 'wt.bagof Mira\n' > "$HA"; waitfor "$HL" "bagof Mira" 10

# --- 2. The joiner drops with the shop open ---
cp "$JL" "$WORK/join-first.log"
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; waitfor "$HL" "Coop: tester left " 30; sleep 1
printf 'wt.closetrade\n' > "$HA"; waitfor "$HL" "Coop: the shop is over" 15
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitcount "$HL" "tester is in the world" 2 90; sleep 5
j "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1

# --- 3. The joiner leaves in the middle of a conversation they started ---
n=$(grep -c "tester suggests answer 1" "$HL")
printf 'coop.talk Waylon\nwait 5\ncoop.suggest 1\n' > "$JA"; waitcount "$HL" "tester suggests answer 1" $((n + 1)) 30; sleep 2
shot 4-vote
# The conversation's place (Waylon, in another room) out of the host's sight: drawn on both screens, not black.
h "$SKILL/shot.sh" "$WORK/view-talk-host.png" >/dev/null 2>&1; j "$SKILL/shot.sh" "$WORK/view-talk-join.png" >/dev/null 2>&1
printf 'coop.leave\n' > "$JA"; waitfor "$HL" "tester left during the conversation" 20; sleep 3
shot 5-left
h timeout 20 "$SKILL/inp.sh" focus key 0x31 >/dev/null 2>&1; waitfor "$HL" "dialog ended workstest/choices" 15; sleep 2     # the host answers: it ends
shot 6-ended
h "$SKILL/shot.sh" "$WORK/view-ended-host.png" >/dev/null 2>&1
# The leaver joins again from their main menu (the same game process); their order goes through.
printf 'coop.join 127.0.0.1:%s tester\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
waitcount "$HL" "tester is in the world" 3 90; sleep 5
printf 'coop.go 32 23\n' > "$JA"; waitfor "$HL" "Mira: go 32,23" 15; sleep 2
printf 'works.health\n' > "$HA"; waitfor "$HL" "console: works.health" 10
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected in $(basename "$(dirname "$2")"): $3)"; fi; }
never() { if grep -qE "$3" "$2"; then fail=$((fail+1)); echo "FAIL: $1 (found in $(basename "$(dirname "$2")"): $(grep -m1 -E "$3" "$2" | cut -c1-160))"; else pass=$((pass+1)); fi; }
# inorder <what> <log> <first> <then>: a line matching then comes after one matching first.
inorder() { if awk -v a="$3" -v b="$4" '$0 ~ a { f=1; next } f && $0 ~ b { ok=1 } END { exit !ok }' "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 ($4 after $3)"; fi; }
check "a joiner's click opens the trader's conversation on the host" "$HL" "Coop: tester started a conversation with Trader \\(the host answers\\)"
check "... the game's own dialog"                  "$HL" "WorksTest: dialog BigBret1 with Trader"
check "... the joiner follows it"                  "$WORK/join-first.log" "Coop: conversation: .*\\([0-9]+ answers\\)"
check "... with a Barter answer"                   "$HL" "WorksTest: line: .* answers: .*Barter"
inorder "the host picks Barter: the conversation ends" "$HL" "WorksTest: line: .* answers: .*Barter" "WorksTest: dialog ended BigBret1"
inorder "... and the shop opens for everyone"      "$HL" "WorksTest: dialog ended BigBret1" "Coop: shop with Trader opened for everyone"
inorder "... the joiner who started it gets their shop window" "$WORK/join-first.log" "Coop: Trader talks with asd: the host answers" "Coop: shop open: Trader, [0-9]+ items"
check "... and trades from their own bag (the deal goes to the host)" "$WORK/join-first.log" "Coop: deal sent to the host: buying .+; selling currency.sc\\|[0-9]+\\|100"
check "... the host makes that deal"               "$HL" "Coop: tester traded with Trader: bought .+ x[0-9]+; gave .+ x100"
check "... Mira paid 100"                          "$HL" "bagof Mira: .*currency.sc x400"
check "a joiner dropping with the shop open: closed for them" "$HL" "Coop: tester left with the shop open: closed for them"
inorder "... the shop is over once the host closes theirs" "$HL" "Coop: tester left with the shop open" "Coop: the shop is over .0 joiners' windows closed with it"
check "... and the player comes back to Mira"      "$HL" "Coop: tester is back, playing Mira"
never "... with no shop opening by itself"         "$JL" "Coop: shop (open|updated)"
check "a joiner's conversation with Waylon"        "$HL" "Coop: tester started a conversation with Waylon \\(the host answers\\)"
check "the joiner leaves in the middle: it stays with the host, the vote goes" "$HL" "Coop: tester left during the conversation: it stays with the host \\(their suggestion is gone\\)"
inorder "... the host answers after that and it ends" "$HL" "Coop: tester left during the conversation" "WorksTest: dialog ended workstest/choices"
check "... the leaver's own views are closed"      "$JL" "Coop: left: the host's conversation and shop are closed here"
[ "$(grep -c "Coop: tester is back, playing Mira" "$HL")" -ge 2 ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: the leaver joins again"; }
inorder "... and their order goes through (no conversation left going)" "$HL" "WorksTest: dialog ended workstest/choices" "Mira: go 32,23"
never "... not refused for a conversation"          "$JL" "wait: a conversation is going"
# lit <png>: the share of the world's part of the screen (above the conversation window, HUD rows left out) that isn't
# black, in percent (the shroud draws nothing at all: 0,0,0).
lit() { python3 -I - "$1" <<'PY' 2>/dev/null || echo 0
import sys
from PIL import Image
im = Image.open(sys.argv[1]).convert("RGB"); w, h = im.size
px = [im.getpixel((x, y)) for x in range(0, w, 16) for y in range(int(h * 0.06), int(h * 0.62), 16)]
print(int(100 * sum(1 for p in px if sum(p) > 30) / len(px)))
PY
}
check "a conversation out of the host's sight: the whole map is shown" "$HL" "Coop: conversation: Waylon is out of the host's sight: the whole map is shown"
check "... on the joiner's screen too"            "$JL" "Coop: conversation: the whole map shown \\(the host's view\\)"
for v in talk-host talk-join ended-host; do
    n=$(lit "$WORK/view-$v.png")
    if [ "${n:-0}" -ge 10 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: the world is drawn ($v: ${n:-0}% of the world's pixels not black, expected >= 10; $WORK/view-$v.png)"; fi
done
check "... after it, the host's view back on their character" "$HL" "Coop: conversation over: the view back on asd"
check "nothing failed to start (host)"             "$HL" "parts that didn't start: none"
never "no patch failed (host)"                      "$HL" "UnderRailWorks: patch .* failed"
never "no patch failed (joiner)"                    "$JL" "UnderRailWorks: patch .* failed"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op talk and shop test: $pass passed, $fail failed (logs: $HL, $JL, $WORK/join-first.log)"
[ "$fail" -eq 0 ]
