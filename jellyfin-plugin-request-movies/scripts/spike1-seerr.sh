#!/usr/bin/env bash
# Spike 1: validate the Seerr API BEFORE writing the plugin logic.
# Run against a TEST Seerr instance. Creates and deletes a request and an issue.
#
# Usage:
#   export SEERR_URL=http://seerr:5055 SEERR_KEY=xxxx
#   export TMDB_MOVIE=603          # a test movie (e.g. 603), absent from your library
#   export SEERR_USER_ID=2         # Seerr ID of a NON-admin user (see step 3)
#   ./spike1-seerr.sh
set -u
: "${SEERR_URL:?}" "${SEERR_KEY:?}"
TMDB_MOVIE="${TMDB_MOVIE:-603}"
OUT=./spike1-out; mkdir -p "$OUT"
API="${SEERR_URL%/}/api/v1"

call() { # call <name> <method> <path> [json]
  local name="$1" method="$2" path="$3" body="${4:-}"
  local args=(-sS -o "$OUT/$name.json" -w "%{http_code}" -X "$method" -H "X-Api-Key: $SEERR_KEY")
  [ -n "$body" ] && args+=(-H "Content-Type: application/json" -d "$body")
  local code; code=$(curl "${args[@]}" "$API/$path")
  echo "[$code] $method /$path  -> $OUT/$name.json"
}

echo "== 1. Statut"
call 01-status GET status

echo "== 2. Recherche (encodage strict)"
curl -sS -o "$OUT/02-search.json" -w "[%{http_code}] GET /search -> $OUT/02-search.json\n" \
  -H "X-Api-Key: $SEERR_KEY" -G --data-urlencode "query=Matrix" "$API/search"

echo "== 3. Users (find the Seerr ID and jellyfinUserId)"
call 03-users GET "user?take=100"

if [ -z "${SEERR_USER_ID:-}" ]; then
  echo "Set SEERR_USER_ID (see $OUT/03-users.json) and run again."; exit 0
fi

echo "== 4. User quota"
call 04-quota GET "user/$SEERR_USER_ID/quota"

echo "== 5. Request ON BEHALF OF the user (userId field)"
call 05-request POST request "{\"mediaType\":\"movie\",\"mediaId\":$TMDB_MOVIE,\"is4k\":false,\"userId\":$SEERR_USER_ID}"
REQ_ID=$(sed -n 's/.*"id":\([0-9]*\).*/\1/p' "$OUT/05-request.json" | head -1)
echo "   -> verify requestedBy.id == $SEERR_USER_ID in 05-request.json (request ID: ${REQ_ID:-?})"

echo "== 6. Duplicate request (expected: 409)"
call 06-duplicate POST request "{\"mediaType\":\"movie\",\"mediaId\":$TMDB_MOVIE,\"is4k\":false,\"userId\":$SEERR_USER_ID}"

echo "== 7. Read request status (status, media.status, downloadStatus)"
[ -n "${REQ_ID:-}" ] && call 07-request-get GET "request/$REQ_ID"

echo "== 8. Issue: mediaId = Seerr's INTERNAL media.id"
MEDIA_ID=$(sed -n 's/.*"media":{[^}]*"id":\([0-9]*\).*/\1/p' "$OUT/05-request.json" | head -1)
if [ -n "${MEDIA_ID:-}" ]; then
  call 08-issue POST issue "{\"issueType\":1,\"message\":\"Test spike 1\",\"mediaId\":$MEDIA_ID}"
else
  echo "   media.id not found: inspect 05-request.json and create the issue manually."
fi

echo
echo "== 9. QUOTA TEST (manual)"
echo "   In Seerr, set the movie request limit for user $SEERR_USER_ID to 1 per 7 days."
echo "   Repeat step 5 with a DIFFERENT movie (TMDB_MOVIE=...) and keep the response (403 expected)."
echo
echo "== Cleanup (manual, if needed):"
[ -n "${REQ_ID:-}" ] && echo "   curl -X DELETE -H 'X-Api-Key: ...' $API/request/$REQ_ID"
echo "   Also remove the test issue from the Seerr interface."
echo "Share the contents of $OUT (after masking the API key) or the HTTP status codes."
