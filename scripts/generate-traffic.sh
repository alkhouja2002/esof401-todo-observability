#!/usr/bin/env bash
# Sends normal requests and a few bad ones to the API, so the dashboard and the logs have data to show.
# The same as generate-traffic.ps1, for macOS and Linux.
# Run:  bash scripts/generate-traffic.sh 300      (duration in seconds, default 120)

BASE_URL="${BASE_URL:-http://localhost:8080}"
DURATION="${1:-120}"

send() {   # 4xx and 5xx answers are expected, so curl only prints the body
  curl -s -H "Content-Type: application/json" "$@"
}

end=$((SECONDS + DURATION))
round=0
echo "Sending traffic to $BASE_URL for $DURATION seconds (Ctrl+C to stop)"

while [ "$SECONDS" -lt "$end" ]; do
  round=$((round + 1))

  # Normal use: create a todo, list all todos, read the new one, delete every second one
  id=$(send -X POST "$BASE_URL/api/todos" -d "{\"title\":\"Task $round\"}" | sed -n 's/.*"id":\([0-9]*\).*/\1/p')
  send "$BASE_URL/api/todos" > /dev/null
  if [ -n "$id" ]; then
    send "$BASE_URL/api/todos/$id" > /dev/null
    if [ $((round % 2)) -eq 0 ]; then send -X DELETE "$BASE_URL/api/todos/$id" > /dev/null; fi
  fi

  # A few client mistakes, so the logs also contain warnings
  if [ $((round % 5)) -eq 0 ]; then send "$BASE_URL/api/todos/999999" > /dev/null; fi                  # 404
  if [ $((round % 7)) -eq 0 ]; then send -X POST "$BASE_URL/api/todos" -d '{"title":""}' > /dev/null; fi   # 400

  if [ $((round % 20)) -eq 0 ]; then echo "$round rounds sent"; fi
  sleep 0.2
done

echo "Done: $round rounds"
