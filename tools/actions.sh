#!/usr/bin/env bash
# GitHub Actions stay switched off on this repository except while something needs them (a release's VirusTotal
# scan, a docs deploy). This switches them on, does the work, waits for every workflow run that work started, and
# switches them off again (also when the work fails or is interrupted; KEEP_ON=1 leaves them on).
#
#   tools/actions.sh on | off | status
#   tools/actions.sh with <command...>        e.g. tools/actions.sh with ./release.sh --dev -F notes.md
#   tools/actions.sh run <workflow> [-f key=value ...]   e.g. tools/actions.sh run docs.yml
#                                                        tools/actions.sh run virustotal.yml -f tag=v0.0.1-dev.1
#
# Needs: gh, logged in with admin rights on the repository. Runs on any system with bash and gh (Linux, macOS,
# Windows' Git Bash).
set -euo pipefail
REPO="${REPO:-Rhiyo/UnderRailWorks}"
API="repos/$REPO/actions/permissions"

state() { gh api "$API" --jq .enabled; }
on()    { gh api -X PUT "$API" -F enabled=true -f allowed_actions=all >/dev/null; echo "actions: on"; }
off()   { gh api -X PUT "$API" -F enabled=false >/dev/null; echo "actions: off"; }

# Every run created after $1 (ISO time), until all are completed. A release's workflows start a few seconds after the
# release is published, so it waits a little for them to appear before deciding there is nothing to wait for.
wait_runs() {
    local since="$1" quiet=0 pending
    while :; do
        sleep 15
        pending=$(gh api "repos/$REPO/actions/runs?per_page=50&created=%3E%3D$since" \
            --jq '[.workflow_runs[] | select(.status != "completed")] | length')
        local total; total=$(gh api "repos/$REPO/actions/runs?per_page=50&created=%3E%3D$since" --jq '.workflow_runs | length')
        if [ "$pending" -gt 0 ]; then quiet=0; echo "actions: $pending run(s) still going"
        elif [ "$total" -gt 0 ] || [ $((quiet += 1)) -ge 4 ]; then break; fi
    done
    gh api "repos/$REPO/actions/runs?per_page=50&created=%3E%3D$since" \
        --jq '.workflow_runs[] | "actions: \(.name) \(.display_title): \(.conclusion) \(.html_url)"'
}

with_actions() {     # runs "$@" with Actions on, then waits and switches them off
    local since; since=$(date -u +%Y-%m-%dT%H:%M:%SZ)
    on
    trap '[ "${KEEP_ON:-0}" = 1 ] || off' EXIT
    "$@"
    wait_runs "$since"
}

case "${1:-}" in
    on) on ;;
    off) off ;;
    status) echo "actions: $( [ "$(state)" = true ] && echo on || echo off)" ;;
    with) shift; [ $# -gt 0 ] || { echo "usage: $0 with <command...>" >&2; exit 2; }; with_actions "$@" ;;
    run) shift; wf="${1:?usage: $0 run <workflow> [-f key=value ...]}"; shift
         with_actions gh workflow run "$wf" -R "$REPO" "$@" ;;
    *) sed -n '2,12p' "$0"; exit 2 ;;
esac
