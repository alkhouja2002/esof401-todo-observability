# To-Do API: package, deploy and observe

[![CI/CD](https://github.com/alkhouja2002/esof401-todo-observability/actions/workflows/ci-cd.yml/badge.svg)](https://github.com/alkhouja2002/esof401-todo-observability/actions/workflows/ci-cd.yml)

A small To-Do REST API in C# (ASP.NET Core, .NET 10) and everything needed to run it like a production service: a container image, a CI/CD pipeline that tests, publishes and smoke tests every change, and monitoring with metrics, a dashboard and alerts.

Final project for **ESOF401 Software Deployment and Maintenance**.

| Phase | Tool | What it does in this project |
|---|---|---|
| Packaging | **Docker + Docker Compose** | Multi-stage image that runs as a non-root user with a built-in health check. One `docker compose up` starts the API, Prometheus and Grafana. |
| CI/CD | **GitHub Actions + GHCR** | Builds and tests every push, publishes the image to GitHub Container Registry, then deploys that exact image to a staging environment and smoke tests it. |
| Monitoring | **Prometheus + Grafana** | Prometheus scrapes the API every 5 s and evaluates 3 alert rules. Grafana starts with the data source and dashboard already provisioned from files. |

## Architecture

```mermaid
flowchart LR
  dev(["Developer"])
  user(["Browser or<br/>traffic script"])

  subgraph github["GitHub"]
    repo["Repository<br/>main branch"]
    subgraph actions["GitHub Actions: ci-cd.yml"]
      build["1. Build and test<br/>16 tests"]
      pkg["2. Build and<br/>push image"]
      stage["3. Staging<br/>smoke test"]
    end
    ghcr[("GHCR<br/>todo-api image")]
  end

  subgraph host["Docker host: docker compose up"]
    api["todo-api :8080<br/>/api/todos<br/>/health, /metrics"]
    prom["Prometheus :9090<br/>scrape every 5 s<br/>3 alert rules"]
    graf["Grafana :3000<br/>dashboard"]
    logs["JSON logs<br/>(stdout)"]
  end

  dev -- "git push" --> repo
  repo -- "triggers" --> build
  build --> pkg --> stage
  pkg -- "push" --> ghcr
  ghcr -- "pull by digest" --> stage
  user -- "HTTP" --> api
  graf -- "PromQL" --> prom
  prom -- "scrape /metrics" --> api
  api --> logs
```

The top row is the delivery path, the bottom row is the running system. Locally Compose builds the `todo-api` image from the Dockerfile; the same image is published to GHCR as `ghcr.io/alkhouja2002/todo-api`.

More detail (components, the layers inside the API, design decisions): [docs/architecture.md](docs/architecture.md).

## Quick start

You need **Docker** with Compose v2 (Docker Desktop on Windows and macOS) and **git**. The .NET 10 SDK is only needed to run the tests outside Docker.

```bash
git clone https://github.com/alkhouja2002/esof401-todo-observability.git
cd esof401-todo-observability
cp .env.example .env            # then open .env and set your name, student ID and a Grafana password
docker compose up -d --build
docker compose ps               # after about 10 s todo-api shows "(healthy)"
```

| Service | URL | Notes |
|---|---|---|
| API | http://localhost:8080/api/todos | |
| Health | http://localhost:8080/health | status, version, uptime and the student from `.env` |
| Metrics | http://localhost:8080/metrics | Prometheus text format |
| Prometheus | http://localhost:9090 | *Status → Targets* and *Alerts* |
| Grafana | http://localhost:3000 | user `admin`, password `GRAFANA_ADMIN_PASSWORD` from `.env`; opens on the To-Do dashboard |

Stop with `docker compose down`. Metrics and Grafana settings are kept in named volumes; `docker compose down -v` deletes them too.

To run only the published image, without cloning or building:

```bash
docker run --rm -p 8080:8080 ghcr.io/alkhouja2002/todo-api:latest
```

## API

| Method | Path | Success | Errors |
|---|---|---|---|
| `GET` | `/api/todos` | `200` list of todos, ordered by id | |
| `GET` | `/api/todos/{id}` | `200` the todo | `404` unknown id |
| `POST` | `/api/todos` | `201` the new todo, with a `Location` header | `400` title missing, blank or longer than 200 characters |
| `DELETE` | `/api/todos/{id}` | `204` | `404` unknown id |
| `GET` | `/health` | `200` health report (`503` when unhealthy) | |
| `GET` | `/metrics` | `200` Prometheus metrics | |

```bash
curl -X POST localhost:8080/api/todos -H "Content-Type: application/json" -d '{"title":"Write the report"}'
curl localhost:8080/api/todos
curl localhost:8080/api/todos/1
curl -X DELETE localhost:8080/api/todos/1
```

In Windows PowerShell, `curl` is an alias for another command, so use `Invoke-RestMethod`:

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:8080/api/todos -ContentType application/json -Body '{"title":"Write the report"}'
Invoke-RestMethod http://localhost:8080/api/todos
```

Errors use the standard [Problem Details](https://www.rfc-editor.org/rfc/rfc9457) format:

```json
{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.","status":400,"errors":{"title":["Title is required."]}}
{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.5","title":"Not Found","status":404,"detail":"Todo 42 was not found."}
```

Todos are kept in memory, so they are lost when the container restarts. That keeps the project small; a real service would use a database.

## Configuration

All settings come from `.env` (copied from [.env.example](.env.example)). `.env` is in `.gitignore`, so personal data and passwords never reach the repository.

| Variable | Default in `.env.example` | Used for |
|---|---|---|
| `STUDENT_NAME`, `STUDENT_ID` | `Your Name`, `000000000` | shown by `/health`, the startup log, the `app_info` metric and the dashboard |
| `GRAFANA_ADMIN_PASSWORD` | `change-me` | Grafana `admin` password. Required: Compose refuses to start without it. |
| `CHAOS_ERROR_RATE` | `0.02` | share of `/api` requests that fail with a 500 on purpose (0 = off) |
| `CHAOS_SLOW_RATE` | `0.03` | share of `/api` requests that are slowed down on purpose |
| `CHAOS_SLOW_DELAY_MS` | `1500` | how long a slowed request waits |

Compose passes them to the API as `Student__Name`, `Chaos__ErrorRate` and so on; .NET reads `__` as a section separator (`Student:Name`).

**Why fault injection?** A healthy demo app never fails, so the dashboard and alerts would have nothing to show. `ChaosMiddleware` fails or delays a small share of `/api` requests at random. `/health` and `/metrics` are never affected.

## Observability

### Logs

The API writes structured JSON to stdout, one object per line, which Docker collects:

```bash
docker compose logs -f todo-api
docker compose logs todo-api | grep '"LogLevel":"Error"'                        # bash
docker compose logs todo-api | Select-String '"LogLevel":"Error"'               # PowerShell
```

```json
{"Timestamp":"2026-12-20T15:55:39.038Z","EventId":0,"LogLevel":"Warning","Category":"TodoApi.Application.TodoService","Message":"Todo 279 not found","State":{"TodoId":279,"{OriginalFormat}":"Todo {TodoId} not found"}}
```

| Level | When |
|---|---|
| `Information` | startup, successful requests, todo created or deleted |
| `Warning` | 4xx responses, validation failures, unknown ids, requests slower than 1 s |
| `Error` | 5xx responses and unhandled exceptions, with the stack trace |

Health checks and Prometheus scrapes are not logged, so they do not bury the real requests.

### Metrics

| Metric | Type | Source |
|---|---|---|
| `http_requests_received_total{code,method,endpoint}` | counter | prometheus-net HTTP middleware |
| `http_request_duration_seconds{code,method,endpoint}` | histogram | prometheus-net HTTP middleware |
| `todo_items_created_total` | counter | the app (business metric) |
| `todo_items_current` | gauge | the app (business metric) |
| `app_info{version,student_name,student_id}` | gauge, always 1 | the app; the dashboard reads the student from it |
| `process_*`, `dotnet_*` | various | .NET runtime and process |

### Dashboard

Grafana opens on **ESOF401 - To-Do API** (folder *ESOF401*), loaded from [monitoring/grafana/dashboards/todo-api.json](monitoring/grafana/dashboards/todo-api.json): student and version, API up/down, uptime, total requests, error rate, todos stored, request rate per endpoint, responses by status class, 5xx error rate, p50/p95/p99 latency, todos over time and active alerts. Run the traffic script below to fill it.

### Alerts

Defined in [monitoring/prometheus/alert.rules.yml](monitoring/prometheus/alert.rules.yml) and shown on the Prometheus *Alerts* page and on the dashboard.

| Alert | Fires when | For | Severity |
|---|---|---|---|
| `TodoApiDown` | Prometheus cannot scrape the API (`up == 0`) | 30 s | critical |
| `HighErrorRate` | more than 5% of `/api` requests return 5xx | 1 m | warning |
| `HighLatencyP95` | the 95th percentile of `/api` latency is above 1 s | 1 m | warning |

An alert is *pending* while its condition is true but the `for` time has not passed yet, then *firing*. To see two of them fire:

```bash
# TodoApiDown: pending within ~10 s, firing 30 s later
docker compose stop todo-api
docker compose start todo-api

# HighErrorRate (bash): restart the API with 25% errors, send traffic for 3 minutes, then go back to .env
CHAOS_ERROR_RATE=0.25 docker compose up -d todo-api
./scripts/generate-traffic.sh 180
docker compose up -d todo-api
```

```powershell
# HighErrorRate (PowerShell)
$env:CHAOS_ERROR_RATE = "0.25"; docker compose up -d todo-api
powershell -ExecutionPolicy Bypass -File scripts/generate-traffic.ps1 -DurationSeconds 180
Remove-Item Env:CHAOS_ERROR_RATE; docker compose up -d todo-api
```

Notifications (email, chat) would need Alertmanager, which is outside the scope of this project.

## Generating traffic

Both scripts create, list, read and delete todos, and also send invalid titles (400) and unknown ids (404) for the given number of seconds, then print how many responses of each status code they got.

```bash
./scripts/generate-traffic.sh 300                     # Linux, macOS, Git Bash
```
```powershell
powershell -ExecutionPolicy Bypass -File scripts/generate-traffic.ps1 -DurationSeconds 300
```

## Tests

```bash
dotnet test                       # 16 tests, needs the .NET 10 SDK
bash scripts/smoke-test.sh        # 10 checks against the running stack
```

- **Unit tests** (9): `TodoService` with the in-memory repository and a fake metrics class: trimming, validation limits, counts reported to metrics, delete of unknown ids.
- **Integration tests** (7): the real app in memory with `WebApplicationFactory`: every endpoint, `/health`, `/metrics` and the chaos middleware.
- **Smoke test**: the running containers end to end: API, metrics, Prometheus scraping the API and its alert rules, Grafana. The pipeline runs it after every deployment to staging.

## CI/CD pipeline

[.github/workflows/ci-cd.yml](.github/workflows/ci-cd.yml) runs on every push and pull request to `main`, and by hand from the *Actions* tab.

| Job | Runs on | What it does |
|---|---|---|
| **Build and test** | every run | restore, Release build, 16 tests; the results (`.trx`) are kept as a run artifact |
| **Build and push image** | after the tests pass | builds the image with Buildx and pushes it to `ghcr.io/alkhouja2002/todo-api` as `latest` and `sha-<commit>`; pull requests only build it |
| **Deploy to staging and smoke test** | pushes to `main` | pulls the image just pushed **by digest**, starts the full stack with Compose, runs `scripts/smoke-test.sh`, prints the API logs and removes everything |

No secrets are stored in the repository: GitHub creates a short-lived `GITHUB_TOKEN` for each run, and only the publishing job gets permission to write packages. Staging is a temporary environment on the GitHub runner that is created and deleted in each run.

## Project structure

```
src/TodoApi/
  Domain/            TodoItem
  Application/       TodoService and the interfaces it depends on (ITodoRepository, ITodoMetrics)
  Infrastructure/    in-memory repository, Prometheus metrics
  Endpoints/         HTTP endpoints for /api/todos
  Observability/     request logging, chaos, app_info metric
  Health/            health check and the JSON health report
  Extensions/        service registration and middleware order
tests/TodoApi.Tests/ unit and integration tests
monitoring/
  prometheus/        prometheus.yml (scrape config), alert.rules.yml
  grafana/           provisioning (data source, dashboard provider), dashboards/todo-api.json
scripts/             generate-traffic (.ps1, .sh), smoke-test.sh
.github/workflows/   ci-cd.yml
Dockerfile, docker-compose.yml, .env.example
```

## Troubleshooting

| Problem | Fix |
|---|---|
| `failed to connect to the docker API at npipe:////./pipe/dockerDesktopLinuxEngine` | Docker Desktop is not running. Start it and wait for *Engine running*. |
| `required variable GRAFANA_ADMIN_PASSWORD is missing a value: set GRAFANA_ADMIN_PASSWORD in .env` | `.env` is missing. Run `cp .env.example .env`. |
| `Bind for 0.0.0.0:8080 failed: port is already allocated` (or 9090, 3000) | Another program uses the port. Stop it, or change the left side of the mapping in `docker-compose.yml`, e.g. `"8081:8080"`. |
| Grafana rejects the password after you changed it in `.env` | Grafana sets the admin password only the first time it starts. Change it in Grafana, or reset everything with `docker compose down -v`. |
| PowerShell: `running scripts is disabled on this system` | Run the script with `powershell -ExecutionPolicy Bypass -File scripts/generate-traffic.ps1`. |
| Git Bash turns `/etc/...` into `C:/Program Files/Git/etc/...` in `docker` commands | Put `MSYS_NO_PATHCONV=1` in front of the command, or use PowerShell. |
| The dashboard is empty | Check that `todo-api` is *UP* on Prometheus *Status → Targets*, then run a traffic script. |
