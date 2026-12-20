# Architecture

The system overview diagram is in the [README](../README.md#architecture). This page explains the parts and the decisions behind them.

## Two flows

**Delivery (left side of the diagram).** A push to `main` starts the GitHub Actions pipeline. The code is built and tested first; only if all tests pass is a container image built and pushed to GitHub Container Registry, tagged `latest` and `sha-<commit>`. The last job pulls that image by its digest, starts it together with Prometheus and Grafana, and runs a smoke test against the running stack. A failure at any stage stops the stages after it.

**Runtime (right side).** Users and the traffic scripts call the API. Prometheus pulls `/metrics` from the API every 5 seconds, stores the samples and evaluates the alert rules. Grafana does not talk to the API at all: it sends PromQL queries to Prometheus. Logs take a separate path: the API writes JSON lines to stdout and Docker stores them, so `docker compose logs` reads them.

## Components

| Container | Image | Port | Role |
|---|---|---|---|
| `todo-api` | built from [Dockerfile](../Dockerfile) (`ghcr.io/alkhouja2002/todo-api` in CI) | 8080 | the REST API, `/health` and `/metrics` |
| `prometheus` | `prom/prometheus:v3.17.0` | 9090 | scrapes metrics, stores them for 7 days, evaluates alert rules |
| `grafana` | `grafana/grafana:13.4.0` | 3000 | dashboard, provisioned from files at startup |

Compose puts the three containers on one private network, where each service name is also a DNS name. That is why Prometheus scrapes `todo-api:8080` and Grafana queries `http://prometheus:9090`: inside a container, `localhost` is that container itself.

The image is built in two stages. The first stage uses the .NET SDK image to restore and publish the app; the second copies only the published output into the smaller ASP.NET runtime image. The final image has no SDK or source code, runs as the non-root `app` user, and has a `HEALTHCHECK` that calls `/health` every 10 seconds, so `docker compose ps` shows whether the API is healthy and not only whether its process is running.

## Inside the API

```mermaid
flowchart TB
  subgraph endpoints["Endpoints (HTTP)"]
    todo["TodoEndpoints<br/>/api/todos"]
  end

  subgraph infrastructure["Infrastructure (details)"]
    repo["InMemoryTodoRepository"]
    metrics["PrometheusTodoMetrics"]
  end

  subgraph application["Application (business rules)"]
    service["TodoService<br/>validation, logging"]
    irepo[["ITodoRepository"]]
    imetrics[["ITodoMetrics"]]
  end

  domain["Domain: TodoItem"]

  todo -- "ITodoService" --> service
  service --> irepo
  service --> imetrics
  repo -. "implements" .-> irepo
  metrics -. "implements" .-> imetrics
  service --> domain
```

Every arrow means "depends on". Both the endpoints and the infrastructure point at the application layer, and nothing in the application layer points outwards.

The code is split into layers, and the dependencies point inwards:

- **Domain** holds the `TodoItem` record and knows nothing else.
- **Application** holds the business rules in `TodoService`: a title is required, is trimmed and has at most 200 characters. The service depends only on the interfaces `ITodoRepository` and `ITodoMetrics`, which are defined in the same layer.
- **Infrastructure** implements those interfaces: an in-memory repository and a class that updates the Prometheus metrics.
- **Endpoints** translate HTTP to service calls and results back to status codes.

This is the Dependency Inversion principle: the business rules do not depend on storage or on Prometheus. Swapping the in-memory store for a database means writing one new class that implements `ITodoRepository` and changing one line of registration; `TodoService` and its tests stay the same. The unit tests use the same seam, replacing the Prometheus metrics with a small fake class.

### Request pipeline

Every request passes through the middleware in this order ([WebApplicationExtensions.cs](../src/TodoApi/Extensions/WebApplicationExtensions.cs)):

| # | Middleware | Why it sits here |
|---|---|---|
| 1 | `RequestLoggingMiddleware` | outermost, so it sees the final status code and the full duration |
| 2 | `UseRouting` | picks the endpoint, so the next step can label metrics by route |
| 3 | `UseHttpMetrics` | counts requests and records their duration per endpoint and status code |
| 4 | `PreserveEndpointMiddleware` | puts the route back after the exception handler clears it, so 500s keep their endpoint label |
| 5 | `UseExceptionHandler` | turns an unhandled exception into a 500 Problem Details response and an `Error` log |
| 6 | `ChaosMiddleware` | innermost, so the faults it injects go through the same error handling, logging and metrics as real ones |

## Design decisions

| Decision | Reason | Trade-off |
|---|---|---|
| Prometheus **pulls** metrics | the app only exposes `/metrics` and needs no address or credentials for the monitoring system; a failed scrape is itself a signal (`up == 0`, the `TodoApiDown` alert) | Prometheus must be able to reach the app over the network |
| Grafana **provisioned from files** | the data source and dashboard are in git, reviewed like code and identical on every machine | changes made in the Grafana UI are blocked; edit the JSON file instead |
| Staging deploys the image **by digest** | a tag such as `latest` can move to another image; a digest names exactly one, so staging tests the image that was just pushed | digests are not human friendly, so the tags are kept as well |
| `GITHUB_TOKEN` instead of a personal token | created per run, expires with it, and only the publishing job may write packages | none for this project |
| **In-memory** storage | keeps the project focused on deployment and observability | data is lost on restart (visible on the dashboard as the todo count dropping to 0) |
| **Fault injection** (`CHAOS_*`) | gives the dashboards and alerts real errors and slow requests to show | must be set to 0 in a real deployment; the staging job turns it off |
| Personal data only in `.env` | the repository is public; `.env` is git-ignored | each person creates their own `.env` from `.env.example` |
