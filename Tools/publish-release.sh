#!/usr/bin/env bash
# Publishes the project source and the current Android APK to GitHub.
# The APK becomes a GitHub Release asset so it can be downloaded on the
# Quest browser from:
#   https://github.com/<owner>/<repo>/releases/latest   (link on the main menu)
# Uses the GitHub login already stored in the Windows git credential manager.
# Usage: bash Tools/publish-release.sh [tag] [release notes]
#   tag defaults to v<year>.<month>.<day>-<hhmm>
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
GH_REPO="${GH_REPO:-jkdka926-glitch/fortgila}"
APK="Builds/Android/Fortgila.apk"
TAG="${1:-v$(date +%Y.%m.%d-%H%M)}"
NOTES="${2:-Fortgila VR battle royale - standalone APK for Meta Quest 3S. Install: download Fortgila.apk, tap it, allow install from this source.}"

[ -f "$APK" ] || { echo "ERROR: $APK not found. Build the Android APK first."; exit 1; }

# Token from the git credential store (never printed).
CRED="$(printf 'protocol=https\nhost=github.com\n\n' | GIT_TERMINAL_PROMPT=0 git credential fill 2>/dev/null || true)"
GH_USER="$(printf '%s\n' "$CRED" | sed -n 's/^username=//p')"
GH_TOKEN="$(printf '%s\n' "$CRED" | sed -n 's/^password=//p')"
[ -n "$GH_TOKEN" ] || { echo "ERROR: no GitHub login in the git credential store."; exit 1; }
echo "Using GitHub account: $GH_USER  repo: $GH_REPO"

api() { curl -sS -H "Authorization: Bearer $GH_TOKEN" -H "Accept: application/vnd.github+json" "$@"; }

# 1. Make sure the repository exists (public, so the headset can download without a login).
CODE="$(curl -s -o /dev/null -w '%{http_code}' https://api.github.com/repos/$GH_REPO)"
if [ "$CODE" = "404" ]; then
  echo "Creating public repository $GH_REPO ..."
  api -X POST https://api.github.com/user/repos \
    -d "{\"name\":\"${GH_REPO#*/}\",\"description\":\"Fortgila - VR battle royale for Meta Quest 3S (Gorilla Tag movement + Fortnite gameplay), standalone\",\"private\":false}" \
    | grep -q '"full_name"' || { echo "ERROR: could not create repository"; exit 1; }
fi

# 2. Commit and push the source (Builds/, Library/, Logs/, node_modules/ are ignored).
if [ ! -d .git ]; then git init -q -b main; fi
git config user.name >/dev/null 2>&1 || git config user.name "$GH_USER"
git config user.email >/dev/null 2>&1 || git config user.email "$GH_USER@users.noreply.github.com"
git add -A
if ! git diff --cached --quiet; then
  git commit -q -m "${2:-Release $TAG}"
fi
git remote get-url origin >/dev/null 2>&1 && git remote set-url origin "https://github.com/$GH_REPO.git" || git remote add origin "https://github.com/$GH_REPO.git"
git -c credential.helper= -c "credential.helper=!f() { echo username=$GH_USER; echo password=$GH_TOKEN; }; f" push -q -u origin main
echo "Source pushed to https://github.com/$GH_REPO"

# 3. Create the release and upload the APK.
BODY="$(printf '%s' "$NOTES" | sed 's/"/\\"/g')"
REL="$(api -X POST "https://api.github.com/repos/$GH_REPO/releases" \
  -d "{\"tag_name\":\"$TAG\",\"name\":\"Fortgila $TAG\",\"body\":\"$BODY\",\"draft\":false,\"prerelease\":false}")"
REL_ID="$(printf '%s' "$REL" | sed -n 's/.*"id": *\([0-9][0-9]*\).*/\1/p' | head -1)"
if printf '%s' "$REL" | grep -q '"already_exists"'; then
  REL_ID="$(api "https://api.github.com/repos/$GH_REPO/releases/tags/$TAG" | sed -n 's/.*"id": *\([0-9][0-9]*\).*/\1/p' | head -1)"
fi
[ -n "$REL_ID" ] || { echo "ERROR: release failed: $REL"; exit 1; }

# Replace an asset with the same name if this tag is reused.
OLD_ASSET="$(api "https://api.github.com/repos/$GH_REPO/releases/$REL_ID/assets" | sed -n 's/.*"url": *"\([^"]*Fortgila.apk\)".*/\1/p' | head -1)"
if [ -n "$OLD_ASSET" ]; then api -X DELETE "$OLD_ASSET" >/dev/null || true; fi

UP="$(curl -sS -X POST -H "Authorization: Bearer $GH_TOKEN" -H "Content-Type: application/vnd.android.package-archive" \
  --data-binary @"$APK" "https://uploads.github.com/repos/$GH_REPO/releases/$REL_ID/assets?name=Fortgila.apk")"
printf '%s' "$UP" | grep -q '"name": *"Fortgila.apk"' || { echo "ERROR: upload failed: $UP"; exit 1; }
echo "Release $TAG published."
echo "Download page : https://github.com/$GH_REPO/releases/latest"
echo "Direct APK    : https://github.com/$GH_REPO/releases/latest/download/Fortgila.apk"
