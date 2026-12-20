#!/usr/bin/env bash
# Smoke test for a running stack: the API answers, metrics are exposed, Prometheus scrapes
# the API and loaded the alert rules, and Grafana is up. The CI pipeline runs it after
# deploying to staging; it works locally too, after `docker compose up -d`.
#
#   ./scripts/smoke-test.sh
#   API_URL=http://myhost:8080 PROMETHEUS_URL=http://myhost:9090 GRAFANA_URL=http://myhost:3000 ./scripts/smoke-test.sh
set -euo pipefail

api=${API_URL:-http://localhost:8080}
prometheus=${PROMETHEUS_URL:-http://localhost:9090}
grafana=${GRAFANA_URL:-http://localhost:3000}

body=$(mktemp)
trap 'rm -f "$body"' EXIT
failures=0
todo_id=""

# request METHOD URL [JSON]: prints the status code (000 = no response), keeps the body in $body.
request() {
  local args=(-s -o "$body" -w '%{http_code}' --max-time 10 -X "$1")
  if [ -n "${3:-}" ]; then
    args+=(-H 'Content-Type: application/json' -d "$3")
  fi
  curl "${args[@]}" "$2" || true
}

# check DESCRIPTION FUNCTION: with chaos turned on the app fails some requests on purpose,
# so each check gets three tries. A real defect fails all three.
check() {
  for _ in 1 2 3; do
    if "$2"; then
      echo "PASS  $1"
      return 0
    fi
    sleep 1
  done
  echo "FAIL  $1" >&2
  failures=$((failures + 1))
}

# wait_until DESCRIPTION SECONDS FUNCTION: for services that need time to start.
wait_until() {
  local end=$((SECONDS + $2))
  until "$3"; do
    if [ "$SECONDS" -ge "$end" ]; then
      echo "FAIL  $1 (waited $2 s)" >&2
      failures=$((failures + 1))
      return 0
    fi
    sleep 2
  done
  echo "PASS  $1"
}

api_is_healthy()        { [ "$(request GET "$api/health")" = 200 ] && grep -Eq '"status": *"Healthy"' "$body"; }
todo_is_created()       { [ "$(request POST "$api/api/todos" '{"title":"smoke test"}')" = 201 ] &&
                          todo_id=$(sed -n 's/.*"id":\([0-9]*\).*/\1/p' "$body") && [ -n "$todo_id" ]; }
todo_is_readable()      { [ "$(request GET "$api/api/todos/$todo_id")" = 200 ]; }
todo_is_deleted()       { [ "$(request DELETE "$api/api/todos/$todo_id")" = 204 ]; }
deleted_todo_is_gone()  { [ "$(request GET "$api/api/todos/$todo_id")" = 404 ]; }
empty_title_rejected()  { [ "$(request POST "$api/api/todos" '{"title":""}')" = 400 ]; }
metrics_are_exposed()   { [ "$(request GET "$api/metrics")" = 200 ] &&
                          grep -q '^http_request_duration_seconds_bucket' "$body" &&
                          grep -q '^todo_items_created_total' "$body" &&
                          grep -q '^app_info' "$body"; }
prometheus_scrapes_api() { request GET "$prometheus/api/v1/query?query=up%7Bjob%3D%22todo-api%22%7D" > /dev/null &&
                          grep -q '"value":\[[0-9.]*,"1"\]' "$body"; }
alert_rules_loaded()    { request GET "$prometheus/api/v1/rules" > /dev/null &&
                          grep -q '"name":"TodoApiDown"' "$body" &&
                          grep -q '"name":"HighErrorRate"' "$body" &&
                          grep -q '"name":"HighLatencyP95"' "$body"; }
grafana_is_healthy()    { [ "$(request GET "$grafana/api/health")" = 200 ] && grep -Eq '"database": *"ok"' "$body"; }

echo "Smoke test: API $api, Prometheus $prometheus, Grafana $grafana"

wait_until "API reports Healthy on /health" 90 api_is_healthy
if [ "$failures" -gt 0 ]; then
  exit 1   # every other check needs the API
fi

check "POST /api/todos creates a todo (201)" todo_is_created
if [ -n "$todo_id" ]; then
  check "GET /api/todos/$todo_id returns it (200)" todo_is_readable
  check "DELETE /api/todos/$todo_id removes it (204)" todo_is_deleted
  check "GET /api/todos/$todo_id after delete is 404" deleted_todo_is_gone
fi
check "POST with an empty title is rejected (400)" empty_title_rejected
check "/metrics exposes HTTP and business metrics" metrics_are_exposed
wait_until "Prometheus scrapes the API (up == 1)" 60 prometheus_scrapes_api
check "Prometheus loaded the 3 alert rules" alert_rules_loaded
wait_until "Grafana is up" 60 grafana_is_healthy

if [ "$failures" -gt 0 ]; then
  echo "$failures check(s) failed" >&2
  exit 1
fi
echo "All checks passed"
