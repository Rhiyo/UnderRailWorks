#!/bin/bash
# Keeps this run's game silent: mutes every PipeWire/Pulse stream of a process running in this run's prefix the moment
# it's created (pactl subscribe: an event per new stream), with a sweep every 0.1 s behind it, for as long as the run
# lives. Only this run's streams: the player's own games, devices and default output are never touched. (The game
# needs an audio device, so sound can't be switched off in Wine or SDL: without one it stops with "Could not find a
# suitable audio device". A null sink per run made the desktop switch the player's output to it, Nov 14 2026.)
# Polling alone wasn't enough (Nov 29 2026): while a game starts, the machine is busy and a sweep could take over half
# a second, so the start of the music was heard.
# Started by launch.sh, ended by stop.sh or when the game is gone.
# Usage: mute.sh <prefix>/pfx
pfx="$1"; seen=0; gone=0
run_dir="$(dirname "$(dirname "$pfx")")"     # <run>/prefix/pfx -> <run>

ours() { tr '\0' '\n' < "/proc/$1/environ" 2>/dev/null | grep -Eqx "WINEPREFIX=$pfx/?"; }
# One stream, by id: muted if it's a test run's: named "UnderRail test run" (common.sh's PULSE_PROP, there from the
# stream's first moment) or made by a process of this run's prefix. Its properties can come a moment after the event
# (measured: a stream stayed unmuted for half a second when the process id wasn't there yet): asked again briefly.
mute_one() {
    local i m pid name
    for i in 1 2 3 4 5 6 7 8 9 10; do
        read -r m pid name < <(pactl list sink-inputs 2>/dev/null | awk -v want="$1" '/^Sink Input #/{cur=substr($3,2)} cur==want && /Mute:/{m=$2} cur==want && /application.process.id/{gsub(/"/,"",$3); p=$3} cur==want && /application.name = "UnderRail test run"/{n="test"} END{ if (m != "") print m, (p == "" ? "-" : p), (n == "" ? "-" : n) }')
        [ -z "$m" ] && return     # gone already
        if [ "$name" = test ] || { [ "$pid" != - ] && ours "$pid"; }; then [ "$m" != yes ] && pactl set-sink-input-mute "$1" 1; return; fi
        [ "$pid" != - ] && return     # someone else's stream
        sleep 0.03
    done
}

# New streams as they're made: a listener in its own process group (setsid), so it ends with this muter, all of it.
export pfx; export -f ours mute_one
setsid bash -c 'pactl subscribe 2>/dev/null | while read -r line; do case "$line" in *"'"'"'new'"'"' on sink-input #"*) mute_one "${line##*#}";; esac; done' &
sub=$!
trap 'kill -- -$sub 2>/dev/null' EXIT
trap 'exit 0' TERM INT

while :; do
    any=0
    pactl list sink-inputs 2>/dev/null | awk '/^Sink Input #/{id=substr($3,2); t=0} /Mute:/{m=$2} /application.name = "UnderRail test run"/{t=1} /application.process.id/{gsub(/"/,"",$3); print id, m, $3, t}' |
    while read -r id muted pid test; do
        [ "$test" = 1 ] || ours "$pid" || continue
        [ "$muted" = yes ] || pactl set-sink-input-mute "$id" 1
    done
    # Alive as long as this run's game session (its gamescope, launch.sh's pgid file) runs, then 20 s more. Not the
    # prefix's processes: right after a stop the last run's are still there, and counting from when they went ended
    # the muter before a slow-starting new game opened its sound (heard, Nov 29 2026).
    sess=$(cat "$run_dir/pgid" 2>/dev/null)
    if [ -n "$sess" ] && kill -0 "$sess" 2>/dev/null; then any=1; fi
    if [ $any = 1 ]; then seen=1; gone=0; elif [ $seen = 1 ]; then gone=$((gone+1)); [ $gone -gt 200 ] && exit 0; fi
    timeout 0.1 tail -f /dev/null
done
