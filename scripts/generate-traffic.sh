#!/usr/bin/env bash
# Sends a mix of valid and invalid requests to the To-Do API so the Grafana
# dashboard and the Prometheus alerts have something to show.
# Same traffic as generate-traffic.ps1; needs only bash and curl.
#
#   ./scripts/generate-traffic.sh                          # 120 s against http://localhost:8080
#   ./scripts/generate-traffic.sh 300 http://myhost:8080   # duration in seconds, base URL
#   DELAY=0.1 ./scripts/generate-traffic.sh                # pause between rounds (default 0.2 s)
set -euo pipefail

duration=${1:-120}
base_url=${2:-http://localhost:8080}
delay=${DELAY:-0.2}

if [ "$(curl -s -o /dev/null -w '%{http_code}' --max-time 5 "$base_url/health" || true)" != "200" ]; then
  echo "The API at $base_url is not healthy. Start it with: docker compose up -d" >&2
  exit 1
fi

codes=$(mktemp)      # one status code per line, summarised at the end
response=$(mktemp)   # body of the last response
ids=""               # created ids, oldest first, separated by spaces
last_id=""
round=0

summary() {
  echo "Finished after $round rounds. Responses by status code:"
  sort "$codes" | uniq -c | awk '{ printf "  %-5s %s\n", ($2 == "000" ? "none" : $2), $1 }'
  rm -f "$codes" "$response"
}
trap summary EXIT

# send METHOD PATH [JSON]: prints the status code and keeps the body in $response.
send() {
  local args=(-s -o "$response" -w '%{http_code}' --max-time 10 -X "$1")
  if [ -n "${3:-}" ]; then
    args+=(-H 'Content-Type: application/json' -d "$3")
  fi
  local code
  code=$(curl "${args[@]}" "$base_url$2") || true   # 000 when there is no response
  echo "$code" >> "$codes"
  echo "$code"
}

end=$((SECONDS + duration))
echo "Sending traffic to $base_url for ${duration}s (Ctrl+C to stop)..."

while [ "$SECONDS" -lt "$end" ]; do
  round=$((round + 1))

  if [ "$(send POST /api/todos "{\"title\":\"Task $round\"}")" = "201" ]; then
    last_id=$(sed -n 's/.*"id":\([0-9]*\).*/\1/p' "$response")
    ids="$ids $last_id"
  fi

  send GET /api/todos > /dev/null
  if [ -n "$last_id" ]; then
    send GET "/api/todos/$last_id" > /dev/null
  fi

  if [ $((round % 4)) -eq 0 ]; then
    send POST /api/todos '{"title":"   "}' > /dev/null   # 400
  fi
  if [ $((round % 5)) -eq 0 ]; then
    send GET /api/todos/999999 > /dev/null              # 404
  fi
  if [ $((round % 2)) -eq 0 ] && [ -n "${ids// /}" ]; then
    read -r oldest ids <<< "$ids"
    send DELETE "/api/todos/$oldest" > /dev/null
  fi
  if [ $((round % 25)) -eq 0 ]; then
    echo "  $round rounds sent"
  fi

  sleep "$delay"
done
