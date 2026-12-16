#!/usr/bin/env bash
# Legacy helper for plugin versions that do not load the client script automatically.
# A Jellyfin update may replace index.html, so older plugin versions may need this helper run again.
# Common paths: /usr/share/jellyfin/web/index.html (Linux package); /jellyfin/jellyfin-web/index.html (Docker).
set -euo pipefail

INDEX="${1:-/usr/share/jellyfin/web/index.html}"
TAG='<script plugin="RequestMovies" src="/RequestMovies/client.js?v=1.2.7" defer></script>'

if [ "${1:-}" = "--remove" ] || [ "${2:-}" = "--remove" ]; then
  [ "${1:-}" = "--remove" ] && INDEX="/usr/share/jellyfin/web/index.html"
  sed -i 's#<script plugin="RequestMovies"[^>]*></script>##g' "$INDEX"
  echo "Removed the Request Movies loader from $INDEX"
  exit 0
fi

[ -w "$INDEX" ] || { echo "File not found or not writable: $INDEX (run as root or use the correct path)" >&2; exit 1; }
if grep -q 'plugin="RequestMovies"' "$INDEX"; then
  if grep -Fq "$TAG" "$INDEX"; then
    echo "Request Movies loader is already up to date in $INDEX"
    exit 0
  fi

  cp "$INDEX" "$INDEX.requestmovies.bak"
  sed -i "s#<script plugin=\"RequestMovies\"[^>]*></script>#$TAG#g" "$INDEX"
  if grep -Fq "$TAG" "$INDEX"; then
    echo "Updated the Request Movies loader in $INDEX (backup: $INDEX.requestmovies.bak)"
  else
    echo "Failed to update the Request Movies loader." >&2
    cp "$INDEX.requestmovies.bak" "$INDEX"
    exit 1
  fi
  exit 0
fi

cp "$INDEX" "$INDEX.requestmovies.bak"
sed -i "s#</body>#${TAG}</body>#" "$INDEX"
if grep -q 'plugin="RequestMovies"' "$INDEX"; then
  echo "Installed the Request Movies loader in $INDEX (backup: $INDEX.requestmovies.bak)"
else
  echo "Failed to install the loader: </body> was not found." >&2
  cp "$INDEX.requestmovies.bak" "$INDEX"
  exit 1
fi
