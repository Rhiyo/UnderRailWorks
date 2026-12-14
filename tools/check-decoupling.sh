#!/usr/bin/env bash
# Works stays general, mods stay on its public side (API-RULES.md, "General, not shaped by one mod"). Run by build.sh.
# Fails on:
#   1. the Co-op mod's name in Works' runtime code (src/Runtime): names, comments, log lines, player-facing text;
#   2. a mod or example reaching into Works' non-public members: reflection with NonPublic on one of Works' types,
#      or a Works type looked up by name.
# The mechanical part only: whether a member is general is judgement (the works-api-change skill, step 2).
set -u
HERE="$(cd "$(dirname "$0")/.." && pwd)"; cd "$HERE" || exit 1
bad=0
named=$(grep -rnE '\bCo-op\b|\bCoop[A-Za-z]*\b|\bcoop\.' src/Runtime --include='*.cs' || true)
if [ -n "$named" ]; then echo "check-decoupling: Works' code names the Co-op mod (describe the thing itself; a mod is at most \"e.g. a multiplayer mod\"):" >&2; echo "$named" >&2; bad=1; fi
# Works' own type names (public and internal), from its sources.
types=$(grep -rhoE '\b(class|struct|enum|interface) [A-Z][A-Za-z0-9]+' src/Runtime --include='*.cs' | awk '{print $2}' | sort -u | paste -sd'|')
reach=$(grep -rnE "typeof\(($types)\)\.Get[A-Za-z]+\([^;]*NonPublic|AccessTools\.[A-Za-z]+\(typeof\(($types)\)|GetType\(\"UnderRailWorks|UnderRailWorks\.Internal" mods examples --include='*.cs' | grep -vE '^[^:]+:[0-9]+:\s*//' || true)
# A mod's own types may share a name with nothing in Works; lines about the mod's own classes are not matched above.
if [ -n "$reach" ]; then echo "check-decoupling: a mod reaches into Works' non-public members (add a small general public member to Works instead):" >&2; echo "$reach" >&2; bad=1; fi
[ "$bad" = 0 ] && echo "decoupling: Works' code doesn't name Co-op; no mod reaches into Works' non-public members"
exit $bad
