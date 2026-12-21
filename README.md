# Todo API: package, deploy and observe

[![CI/CD](https://github.com/alkhouja2002/esof401-todo-observability/actions/workflows/ci-cd.yml/badge.svg)](https://github.com/alkhouja2002/esof401-todo-observability/actions/workflows/ci-cd.yml)

A small To-Do REST API in C# (.NET 10), packaged with Docker, built and published by GitHub Actions, and monitored with Prometheus and Grafana.

Final project for **ESOF401 Software Deployment and Maintenance** by Muhammed Shaib ALKHOUJA.

| Phase | Tool | Used for |
|---|---|---|
| Packaging | Docker + Docker Compose | Dockerfile for the API; one `docker compose up` starts the API, Prometheus and Grafana |
| CI/CD | GitHub Actions | build → test → package on every push; the image is pushed to GitHub Container Registry (GHCR) |
| Monitoring | Prometheus + Grafana | Prometheus scrapes `/metrics` and checks 2 alert rules; Grafana shows a 4-panel dashboard |

## Architecture

```mermaid
flowchart LR
  dev(["Developer"]) -- "git push" --> repo["GitHub<br/>repository"]
  repo -- "triggers" --> ci["GitHub Actions<br/>build → test → package"]
  ci -- "push image" --> ghcr[("GHCR<br/>todo-api image")]

  user(["Browser or<br/>traffic script"]) -- "HTTP requests" --> api

  subgraph compose["docker compose"]
    api["todo-api :8080<br/>/api/todos<br/>/health, /metrics"]
    prom["Prometheus :9090<br/>stores metrics<br/>alert rules"]
    graf["Grafana :3000<br/>dashboard"]
  end

  api -- "metrics<br/>(scraped every 5 s)" --> prom
  prom -- "PromQL" --> graf
  api -- "JSON logs<br/>(stdout)" --> logs["docker compose logs"]
```

The arrows show which way the data flows:

- **Code:** a push to `main` starts the pipeline. It builds and tests the code, then builds the Docker image and pushes it to GHCR.
- **Metrics:** the API exposes `/metrics`. Prometheus pulls it every 5 seconds, stores the values and evaluates the alert rules. Grafana queries Prometheus with PromQL to draw the dashboard.
- **Logs:** the API writes one JSON line per event to stdout, and Docker collects them.

## Run it

You need Docker Desktop (or Docker Engine with Compose) and git.

```bash
git clone https://github.com/alkhouja2002/esof401-todo-observability.git
cd esof401-todo-observability
cp .env.example .env          # then choose a Grafana password in .env
docker compose up -d --build
docker compose ps             # after a few seconds todo-api shows "(healthy)"
```

| Service | URL |
|---|---|
| API | http://localhost:8080/api/todos |
| Health | http://localhost:8080/health |
| Metrics | http://localhost:8080/metrics |
| Prometheus | http://localhost:9090 (Status → Targets, Alerts) |
| Grafana | http://localhost:3000 (user `admin`, password from `.env`) → Dashboards → *Todo API* |

Stop everything with `docker compose down`.

### Settings (`.env`)

| Variable | Meaning |
|---|---|
| `GRAFANA_ADMIN_PASSWORD` | password of the Grafana `admin` user. `.env` is ignored by git, so it is never committed. |
| `FAIL_RATE` | share of `/api` requests that fail on purpose with a 500, e.g. `0.02` = 2%. Used to show errors in the logs, the dashboard and the alerts. `0` turns it off. |

## API

| Method | Path | Answer |
|---|---|---|
| GET | `/api/todos` | 200 with all todos |
| GET | `/api/todos/{id}` | 200 with the todo, 404 if it does not exist |
| POST | `/api/todos` | 201 with the new todo, 400 if the title is empty |
| DELETE | `/api/todos/{id}` | 204, 404 if it does not exist |
| GET | `/health` | 200 with the status and the student name |
| GET | `/metrics` | metrics in Prometheus format |

```powershell
# PowerShell
Invoke-RestMethod -Method Post -Uri http://localhost:8080/api/todos -ContentType application/json -Body '{"title":"Write the report"}'
Invoke-RestMethod http://localhost:8080/api/todos
```

```bash
# bash
curl -X POST localhost:8080/api/todos -H "Content-Type: application/json" -d '{"title":"Write the report"}'
curl localhost:8080/api/todos
```

The todos are kept in memory, so they are lost when the container restarts.

## Logs

The API logs in JSON (set in `appsettings.json`), one line per event:

```json
{"Timestamp":"2026-12-21T09:52:15.048Z","EventId":0,"LogLevel":"Warning","Category":"TodoApi","Message":"Todo 999 not found","State":{"Id":999,"{OriginalFormat}":"Todo {Id} not found"}}
```

| Level | When |
|---|---|
| Information | a todo is listed, created or deleted; the app starts |
| Warning | the client made a mistake: unknown id (404) or empty title (400) |
| Error | a request failed on the server (500) |

```powershell
docker compose logs todo-api                                    # all logs
docker compose logs todo-api | Select-String '"LogLevel":"Error"'  # only errors (PowerShell)
docker compose logs todo-api | grep '"LogLevel":"Error"'           # only errors (bash)
```

## Monitoring

**Metrics** (on `/metrics`):

- `http_requests_received_total`: request count by status code, method and endpoint (prometheus-net)
- `http_request_duration_seconds`: request duration histogram (prometheus-net)
- `todos_created_total`: todos created, a counter written in `Program.cs`

**Dashboard** ([todo-api.json](monitoring/grafana/dashboards/todo-api.json)): requests per second by status code, response time (95th percentile), error rate (5xx) and todos created. Grafana loads it and the Prometheus data source from files at startup, so no manual setup is needed.

**Alerts** ([alert.rules.yml](monitoring/prometheus/alert.rules.yml)), shown on http://localhost:9090/alerts:

| Alert | Fires when |
|---|---|
| `TodoApiDown` | Prometheus cannot read `/metrics` for 30 seconds |
| `HighErrorRate` | more than 10% of `/api` requests return 5xx for 1 minute |

To see them fire:

```powershell
# TodoApiDown
docker compose stop todo-api      # wait about 40 seconds, then:
docker compose start todo-api

# HighErrorRate: 30% errors and traffic for 3 minutes, then back to normal
$env:FAIL_RATE="0.3"; docker compose up -d todo-api
powershell -ExecutionPolicy Bypass -File scripts/generate-traffic.ps1 -DurationSeconds 180
Remove-Item Env:FAIL_RATE; docker compose up -d todo-api
```

```bash
# HighErrorRate on macOS or Linux
FAIL_RATE=0.3 docker compose up -d todo-api
bash scripts/generate-traffic.sh 180
docker compose up -d todo-api     # back to the FAIL_RATE in .env
```

## Generate traffic

[generate-traffic.ps1](scripts/generate-traffic.ps1) (Windows) and [generate-traffic.sh](scripts/generate-traffic.sh) (macOS and Linux) create, list, read and delete todos, and sometimes ask for an unknown id (404) or send an empty title (400):

```powershell
powershell -ExecutionPolicy Bypass -File scripts/generate-traffic.ps1 -DurationSeconds 300
```

```bash
bash scripts/generate-traffic.sh 300
```

## Tests

```bash
dotnet test    # needs the .NET 10 SDK
```

Six integration tests start the app in memory with `WebApplicationFactory` and call every endpoint, `/health` and `/metrics`. The pipeline runs them on every push.

## CI/CD

[ci-cd.yml](.github/workflows/ci-cd.yml) runs on every push and pull request to `main`, and by hand from the Actions tab:

1. **Build and test:** `dotnet build` and `dotnet test`.
2. **Build and push the Docker image:** only if the tests passed. On `main` the image is pushed to `ghcr.io/alkhouja2002/todo-api` with the tags `latest` and the commit id. It logs in with the `GITHUB_TOKEN` that GitHub creates for each run, so no password is stored in the repository.

Run the published image without cloning:

```bash
docker run -p 8080:8080 ghcr.io/alkhouja2002/todo-api:latest
```

## Project structure

```
src/TodoApi/          Program.cs (endpoints, logs, metrics), Todo.cs, TodoStore.cs, appsettings.json
tests/TodoApi.Tests/  TodoApiTests.cs
monitoring/
  prometheus/         prometheus.yml, alert.rules.yml
  grafana/            data source and dashboard provisioning, dashboards/todo-api.json
scripts/              generate-traffic.ps1, generate-traffic.sh
.github/workflows/    ci-cd.yml
Dockerfile, docker-compose.yml, .env.example
```

## Troubleshooting

| Problem | Fix |
|---|---|
| `failed to connect to the docker API` | Docker Desktop is not running. Start it and wait for "Engine running". |
| `set GRAFANA_ADMIN_PASSWORD in .env` | `.env` is missing: `cp .env.example .env` |
| `port is already allocated` | Another program uses port 8080, 9090 or 3000. Stop it or change the left port in `docker-compose.yml`. |
| `running scripts is disabled on this system` | Start the script with `powershell -ExecutionPolicy Bypass -File ...` |
| The dashboard is empty | Check that `todo-api` is UP on Prometheus → Status → Targets, then run the traffic script. |
