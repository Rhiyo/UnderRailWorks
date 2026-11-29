#!/usr/bin/env bash
# stop.sh: ends THIS run only (RUN = this Claude session, see common.sh): the process group launch.sh started
# (gamescope, its reaper, Proton) and the Wine processes in this run's prefix, then removes this run's silent sink and
# its folder with the prefix. Another session's game, gamescope or sink is never touched, even if it runs the same
# test copy. KEEP_PREFIX=1 stop.sh keeps the folder (to look at what the game wrote).
. "$(cd "$(dirname "$0")" && pwd)/common.sh"
[ -d "$RUN_DIR" ] || { echo "no run $RUN (nothing to stop)"; exit 0; }
pgid=$(cat "$RUN_DIR/pgid" 2>/dev/null || true)
if [ "${GRACEFUL:-0}" = 1 ]; then
    # GRACEFUL=1: ask first (the game ignores SIGTERM under Wine, so this mostly waits), then force.
    pid=$(game_pid) && kill "$pid"
    for i in $(seq 15); do game_pid >/dev/null || break; timeout 1 tail -f /dev/null; done
    pid=$(game_pid) && kill -9 "$pid"
    if [ -n "$pgid" ]; then
        kill -TERM -- "-$pgid" 2>/dev/null
        for i in $(seq 5); do kill -0 -- "-$pgid" 2>/dev/null || break; timeout 1 tail -f /dev/null; done
        kill -KILL -- "-$pgid" 2>/dev/null    # headless gamescope can ignore SIGTERM
    fi
    for i in $(seq 20); do [ -z "$(prefix_pids)" ] && break; timeout 1 tail -f /dev/null; done
else
    # Default: a test copy is thrown away (fresh prefix, nothing of the player's), so no waiting: the game, the
    # process group and every Wine process in this run's prefix are killed at once (the graceful way took ~26 s).
    pid=$(game_pid) && kill -9 "$pid" 2>/dev/null
    [ -n "$pgid" ] && kill -KILL -- "-$pgid" 2>/dev/null
fi
# Until the prefix is empty (a process may start another while we kill: a relaunching start file did, Nov 30 2026).
for i in $(seq 40); do ps=$(prefix_pids); [ -z "$ps" ] && break; for p in $ps; do kill -9 "$p" 2>/dev/null; done; timeout 0.25 tail -f /dev/null; done
[ -n "$(prefix_pids)" ] && echo "warning: processes of run $RUN still alive: $(prefix_pids)" >&2
# The muter last: whatever of this run still makes a sound until here stays muted.
m=$(cat "$RUN_DIR/muter" 2>/dev/null || true); [ -n "$m" ] && kill "$m" 2>/dev/null
m=$(cat "$RUN_DIR/sink_module" 2>/dev/null || true)
[ -n "$m" ] && pactl unload-module "$m" 2>/dev/null
if [ "${KEEP_PREFIX:-0}" = 1 ]; then echo "stopped run $RUN; kept $RUN_DIR"; else rm -rf "$RUN_DIR"; echo "stopped run $RUN"; fi
others=$(live_runs | grep -vx "$RUN" || true)
[ -n "$others" ] && echo "(other runs still going, not ours: $(echo $others))"
exit 0
