#!/usr/bin/env bash
# Co-op test: what a joiner does to the world with real input on their own screen (clicks and keys, inp.sh), done by
# the host as their character (two game copies, headless, without Steam; the host and the joiner, Mira, in a co-op
# save in Station Alpha's level 5: its personal computer, the safe (mechanical, 90) and an electronic door (50)).
# 1. A terminal: the joiner clicks the personal computer. Mira walks there and uses it; the conversation opens for the
#    host's character (CoopGame.ObjectDialogsAreThePlayers: "Security Scope: asd") on every screen, under the computer's
#    name on the joiner's too (Dialogs.Start with an object); the joiner votes by clicking an answer; the host answers.
#    The host gives Mira XP mid-conversation (her character comes again, the HUD built again): the conversation's
#    window comes back on the joiner's screen and the vote still works.
# 2. Lockpicking: a plain click on the locked safe: the game's "Locked (lockpicking 90)." reaches the joiner
#    (CoopGame.LockedUse, LOCKED). Then the joiner right-clicks the lockpick in their inventory and clicks the safe (PlayerOrder as an
#    ability on the object, Character.UseAbility on the host). With too little skill the game's "Insufficient skill."
#    reaches the joiner (Locks.Attempted, CoopGame.LastLockOutcome); with enough the safe opens for everyone
#    (ObjectLock.SetLocked on the copy) and a lockpick is used up. A pick on an electronic door: the game's refusal.
# 3. Hacking: the joiner recharges the Haxxor with a fusion cell (an ability aimed at an item:
#    CoopGame.OrderTargetItemId, CoopGame.UseAbilityOnItem), right-clicks the Haxxor and clicks the electronic door: it
#    opens for everyone.
# WorksTest adds 50 to every lock attempt (its Locks.ModifyAttempt handler): the numbers below count on it.
# Screen positions are for 1280x720 with the camera put where the script puts it (wt.cam).
#   tools/smoketest/coop-locks.sh            (after ./build.sh; SHOTS=<folder>: screenshots of both games)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/cooplocks}"; need_save
PORT=27694     # its own (co-op scripts can run at once); not Co-op's default 27650, so a real game here is never joined
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=cooplkh "$@"; }
j() { TEST_GAME="$JOIN" RUN=cooplkj "$@"; }
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
# waitcount <file> <regex> <count> [seconds]: until that many lines match.
waitcount() { local n=0; until [ "$(grep -cE "$2" "$1" 2>/dev/null)" -ge "$3" ] || [ $n -ge ${4:-60} ]; do sleep 1; n=$((n+1)); done; }
shot() { [ -n "${SHOTS:-}" ] && { mkdir -p "$SHOTS"; h "$SKILL/shot.sh" "$SHOTS/$1-host.png" >/dev/null 2>&1; j "$SKILL/shot.sh" "$SHOTS/$1-join.png" >/dev/null 2>&1; }; return 0; }
gamecopy "$HOST" || exit 1; gamecopy "$JOIN" || exit 1
HL="$HOST/UnderRailWorks/UnderRailWorks.log" JL="$JOIN/UnderRailWorks/UnderRailWorks.log"
HA="$HOST/Mods/WorksTest/autorun.txt" JA="$JOIN/Mods/WorksTest/autorun.txt"
# hrun / jrun <console line>: one line on the host / the joiner, waiting for its result.
hrun() { local n; n=$(grep -c "console: " "$HL"); printf '%s\n' "$*" > "$HA"; waitcount "$HL" "console: " $((n + 1)) 15; }
jrun() { local n; n=$(grep -c "console: " "$JL"); printf '%s\n' "$*" > "$JA"; waitcount "$JL" "console: " $((n + 1)) 15; }
ji() { j timeout 30 "$SKILL/inp.sh" "$@" >/dev/null 2>&1; }
hi() { h timeout 30 "$SKILL/inp.sh" "$@" >/dev/null 2>&1; }
# The host answers a joiner's ability with their whole character, which rebuilds the joiner's HUD (their inventory
# opens again): the next input waits for that. sheets: how many times so far.
sheets() { grep -c "world: the player is now Mira" "$JL"; }
aftersheet() { waitcount "$JL" "world: the player is now Mira" $(($1 + 1)) 20; sleep 2; }

coophost cooplkh     # the host at its menu, hosting the save with Mira (gamecopy.sh)
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\nwait 15\ncoop.pick 1\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitfor "$HL" "tester will play Mira" 90; sleep 2
printf 'coop.start\n' > "$HOST/Mods/WorksTest/menurun.txt"; waitfor "$HL" "tester is in the world" 120; sleep 5
hi focus move 640 300; ji focus move 640 300
hrun 'works.var wt_god true'; hrun 'wt.lockjobs'; hrun 'wt.linelog'; jrun 'wt.linelog'; jrun 'wt.objs'

# --- 1. A terminal: the joiner clicks the personal computer (28,23, by the players' start) ---
jrun 'wt.cam 31 22'; sleep 1
ji focus click 436 270
waitfor "$JL" "Coop: conversation: Personal Computer: ::Security Scope" 20
# The world behind the conversation, both screens, four times from its opening (about 2 s apart) (sampled below: drawn, not black).
for t in 0 1 2 3; do h "$SKILL/shot.sh" "$WORK/view-terminal-$t-host.png" >/dev/null 2>&1; j "$SKILL/shot.sh" "$WORK/view-terminal-$t-join.png" >/dev/null 2>&1; sleep 0.6; done
shot 1-terminal
# The host gives Mira XP mid-conversation: her character comes again (SHEET: a new body, the HUD built again)
# and the conversation's window must come back on the joiner's screen (it went with the old HUD; her keys did nothing).
n=$(sheets); nl=$(grep -c "WorksTest: line speaker:" "$JL")
hrun 'wt.xpto Mira 25'; aftersheet "$n"     # (XP: an item would take the bag's first cell the picks below click)
waitcount "$JL" "WorksTest: line speaker:" $((nl + 1)) 15; sleep 1; shot 1-terminal-again
ji focus click 460 648; waitfor "$HL" "tester suggests answer 1" 10     # the joiner clicks "1. Personal Messages": a vote
shot 2-vote
hi focus key 0x32; waitfor "$HL" "WorksTest: dialog ended" 15; sleep 2     # the host answers "2. Exit"

# --- 2. Lockpicking: the safe at 11,23 (mechanical, 90) ---
hrun 'wt.put Mira 12 23'; hrun 'wt.giveto Mira devices\lockpick 2'; hrun 'wt.skillof Mira Lockpicking 0'; sleep 6
jrun 'wt.cam 14 20'; sleep 1
# A plain click on the locked safe (no tool armed): Mira walks there and tries it; the game tells only its own player
# "Locked (lockpicking 90)."; the joiner is told the same (LOCKED).
h2=$(wc -l < "$HL")
ji focus click 362 302; waitfor "$JL" "Coop: lock: use Locked" 20; shot 3-locked; sleep 1
h3=$(wc -l < "$HL")
ji focus move 300 500 key 0x49; sleep 2     # the inventory (I): the lockpick is its first item
n=$(sheets); ji focus rclick 890 256; sleep 1.2; ji click 362 302     # right-click the lockpick, click the safe
waitfor "$JL" "Coop: lock: pick TooDifficult" 25; shot 3-too-difficult; aftersheet "$n"
hrun 'wt.skillof Mira Lockpicking 80'; sleep 6
n=$(sheets); ji focus rclick 890 256; sleep 1.2; ji click 362 302
waitfor "$JL" "Coop: lock: pick Opened" 25; shot 4-picked; aftersheet "$n"
jrun 'wt.objs'; jrun 'wt.bagof Mira'

# --- 3. Hacking: the door at 27,19 (electronic, 50) ---
hrun 'wt.put Mira 28 21'; hrun 'wt.giveto Mira devices\haxxor 1'; hrun 'wt.giveto Mira expendables\energysources\fusioncell 2'; hrun 'wt.skillof Mira Hacking 0'; sleep 7
jrun 'wt.cam 31 16'; sleep 1
# A pick on the electronic door: the game's refusal.
n=$(sheets); ji focus rclick 890 256; sleep 1.2; ji click 300 243
waitfor "$JL" "Coop: lock: pick WrongKind" 25; shot 5-wrong-kind; aftersheet "$n"
# The Haxxor comes empty: the fusion cell's "recharge item" (right-click the cell: the right one of its three uses), then
# the Haxxor in the bag.
n=$(sheets); ji focus rclick 974 256; sleep 1.5; ji click 1017 257; sleep 1.2; ji click 932 256
waitfor "$HL" "Coop: Mira: ability .* at item:.*: used" 15; aftersheet "$n"
n=$(sheets); ji focus rclick 932 256; sleep 1.2; ji click 300 243     # right-click the Haxxor, click the door
waitfor "$JL" "Coop: lock: hack Opened" 25; shot 6-hacked; aftersheet "$n"
jrun 'wt.objs'; hrun 'wt.objs'; hrun 'works.health'
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
never() { if grep -qE "$3" "$2"; then fail=$((fail+1)); echo "FAIL: $1 (found: $3)"; else pass=$((pass+1)); fi; }
is() { if echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (got: $(echo "$2" | cut -c1-200))"; fi; }
# inorder <name> <file> <first> <then>: both lines, the second after the first.
inorder() { local a b; a=$(grep -nE "$3" "$2" | head -1 | cut -d: -f1); b=$(grep -nE "$4" "$2" | tail -1 | cut -d: -f1); if [ -n "$a" ] && [ -n "$b" ] && [ "$b" -gt "$a" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3, then: $4)"; fi; }
j1=$(grep 'objs:' "$JL" | head -1); jN=$(grep 'objs:' "$JL" | tail -1); hN=$(grep 'objs:' "$HL" | tail -1)
check "the joiner got the world"                    "$HL" "Coop: tester is in the world"
check "the zone's locks were read (how many have state-changed actions)" "$HL" "lockjobs: [0-9]+ locks, [0-9]+ with state-changed actions"
# 1. the terminal
# lit <png>: the share of the world's part of the screen (above the conversation window) that isn't black, in percent.
lit() { python3 -I - "$1" <<'PY' 2>/dev/null || echo 0
import sys
from PIL import Image
im = Image.open(sys.argv[1]).convert("RGB"); w, h = im.size
px = [im.getpixel((x, y)) for x in range(0, w, 16) for y in range(int(h * 0.06), int(h * 0.62), 16)]
print(int(100 * sum(1 for p in px if sum(p) > 30) / len(px)))
PY
}
views=""; for t in 0 1 2 3; do views="$views shot $t: host $(lit "$WORK/view-terminal-$t-host.png")%, joiner $(lit "$WORK/view-terminal-$t-join.png")%;"; done
echo "the world behind the terminal's conversation (pixels not black):$views"
for v in 3-host 3-join; do
    n=$(lit "$WORK/view-terminal-$v.png")
    if [ "${n:-0}" -ge 10 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: the world is drawn behind the terminal's conversation ($v: ${n:-0}% not black, expected >= 10)"; fi
done
check "the joiner's click on the computer is a use of it" "$HL" "Coop: Mira: use f7193da6-[0-9a-f-]+: going"
check "... which opens its conversation for the host's character" "$HL" "party: Mira used Personal Computer, which opens a conversation: opened for asd"
check "... the host's window has it, under the computer's name" "$HL" "WorksTest: line speaker: \"Personal Computer\".*, held by asd"
check "... and so does the joiner's, with the host's scope" "$JL" "Coop: conversation: Personal Computer: ::Security Scope: asd \\(personal\\)::"
check "... under the computer's name there too"     "$JL" "WorksTest: line speaker: \"Personal Computer\""
never "... not as the joiner's own character speaking" "$JL" "WorksTest: line speaker: \"Mira\""
check "the joiner's click on an answer is a vote"   "$HL" "Coop: tester suggests answer 1"
inorder "the host answers and it ends for everyone"  "$JL" "Coop: conversation: Personal Computer" "WorksTest: dialog ended coop/listen"
check "the host's XP mid-conversation: Mira's character came again on the joiner's screen" "$JL" "Coop: conversation: shown again \\(this machine's character was made again\\)"
inorder "... and the conversation's window is back before the vote" "$JL" "conversation: shown again" "WorksTest: line speaker: \"Personal Computer\""
# 2. lockpicking
tail -n +"${h2:-1}" "$HL" | head -n $(( ${h3:-1} - ${h2:-1} )) > "$WORK/host-plain-click.log"
check "a plain click on the locked safe is a use of it" "$WORK/host-plain-click.log" "Coop: Mira: use 775e74c0-[0-9a-f-]+: going"
check "... the game finds it locked, and the host passes it on" "$HL" "Coop: Mira used a lock: Locked \\(\"Locked \\(lockpicking 90\\)\\.\"\\), told to tester"
check "... the joiner is told as the game tells its player" "$JL" "Coop: lock: use Locked on Safe: \"Locked \\(lockpicking 90\\)\\.\", over it \"Locked \\(lockpicking 90\\)\\.\", its sound"
is    "the joiner's copy starts with the safe and the door locked" "$j1" "440bb31a Door locked.*775e74c0 Safe locked|775e74c0 Safe locked.*440bb31a Door locked"
check "the lockpick armed and the safe clicked: an ability on the safe, not a plain use" "$HL" "Coop: Mira: ability [a-z0-9]+ \\(item [0-9a-f-]+\\) at 775e74c0-[0-9a-f-]+: used"
tail -n +"${h3:-1}" "$HL" > "$WORK/host-after-plain-click.log"
never "... never a plain use of the safe"           "$WORK/host-after-plain-click.log" "Coop: Mira: use 775e74c0"
check "too little skill: the game's check fails for Mira's skill" "$HL" "Coop: Mira picks Safe \\(skill [0-9]+, lock 90\\): TooDifficult, told to tester"
check "... and the joiner is told as the game tells its player" "$JL" "Coop: lock: pick TooDifficult on Safe: \"Insufficient skill\\.\", over it \"Insufficient skill\""
inorder "with enough skill it opens"                 "$HL" "Coop: Mira picks Safe .*: TooDifficult" "Coop: Mira picks Safe \\(skill [0-9]+, lock 90\\): Opened, told to tester"
check "... the joiner is told"                      "$JL" "Coop: lock: pick Opened on Safe: \"Lock disabled successfully\\.\", over it \"Lock disabled\""
check "... a lockpick is used up on the host"       "$HL" "WorksTest: inventory: stack lockpick 2 -> 1 in Mira's bag"
is    "... and in the joiner's bag"                 "$(grep 'bagof Mira:' "$JL" | tail -1)" "lockpick x1"
is    "... the safe is open on the joiner's copy"   "$jN" "775e74c0 Safe open"
# 3. hacking
check "a pick on the electronic door: refused as the game refuses" "$JL" "Coop: lock: pick WrongKind on Door: \"The lock cannot be disabled in this way because it's not a mechanical lock\\.\", over it \"Impossible\""
check "the fusion cell's recharge aimed at the Haxxor reaches the host with its item" "$HL" "Coop: Mira: ability [a-z0-9]+ \\(item [0-9a-f-]+\\) at item:[0-9a-f-]+:haxxor: used"
check "... and uses a cell up"                      "$HL" "WorksTest: inventory: stack Battery.FusionCell 2 -> 1 in Mira's bag"
check "the Haxxor on the door: Mira's hack opens it" "$HL" "Coop: Mira hacks Door \\(skill [0-9]+, lock 50\\): Opened, told to tester"
check "... the joiner is told"                      "$JL" "Coop: lock: hack Opened on Door: \"Lock disabled successfully\\.\", over it \"Lock disabled\""
is    "... the door is unlocked on the host"        "$hN" "440bb31a Door open"
is    "... and on the joiner's copy"                "$jN" "440bb31a Door open"
never "nothing was refused for a conversation going" "$JL" "wait: a conversation is going"
check "nothing failed to start (host)"             "$HL" "parts that didn't start: none"
never "no patch failed (host)"                      "$HL" "UnderRailWorks: patch .* failed"
never "no patch failed (joiner)"                    "$JL" "UnderRailWorks: patch .* failed"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op locks and terminals test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
