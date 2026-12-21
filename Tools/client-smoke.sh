#!/bin/bash
# Smoke test: runs the Windows test build of Fortgila against a local server
# in auto-queue mode (-fortgilaTest) and prints the test markers from the log.
# Usage: bash Fortgila/Tools/client-smoke.sh [seconds-to-run]
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
RUN="${1:-24}"
CLIENT_ARGS="${CLIENT_ARGS:--fortgilaTest}"
LOG="$ROOT/Logs/client-test.log"
SRVLOG="$ROOT/Logs/server-smoke.log"
SPORT="${SMOKE_PORT:-7777}"
HEALTH=$(curl -s -m 2 "http://127.0.0.1:$SPORT/health" || true)
if [ -z "$HEALTH" ]; then
  echo "[smoke] starting server on port $SPORT"
  (cd "$ROOT/Server" && PORT=$SPORT LOBBY_COUNTDOWN_MS=${SMOKE_LOBBY_MS:-3000} STORM_SPEED=${SMOKE_STORM_SPEED:-1} nohup node server.js > "$SRVLOG" 2>&1 &)
  sleep 2
else
  echo "[smoke] server already running: $HEALTH"
fi
rm -f "$LOG"
echo "[smoke] launching client for ${RUN}s"
# shellcheck disable=SC2086
"$ROOT/Builds/Windows/Fortgila.exe" $CLIENT_ARGS -logFile "$LOG" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 &
sleep "$RUN"
taskkill //F //IM Fortgila.exe > /dev/null 2>&1
echo "--- markers ---"
grep -E "\[FortgilaTest\]|\[Fortgila\]|\[FortgilaScript\]" "$LOG" | sed 's/\r$//' | grep -v "OnStart " | head -40
echo "--- errors ---"
grep -n -E "Exception|NullReference|error CS|ArgumentException|MissingReference|Shader.*not found|does not have a shader" "$LOG" | sed 's/\r$//' | head -15
echo "--- server ---"
cat "$SRVLOG" 2>/dev/null | tail -8
echo "[smoke] done"
