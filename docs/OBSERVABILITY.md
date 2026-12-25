# Watching the Waffle server

The Waffle server reports about itself in three ways. Metrics are numbers over time, such as runs in progress or the
latency of a model. Traces show each step of one request or run, with its duration. Logs are the lines the server writes.
The stack in `docker/` collects all three and shows them in Grafana. [DOCKER.md](DOCKER.md) tells how to start it.

Grafana answers questions about the service: is it working, is it slow, is something filling up? To look into a single
run, trial or answer, use the Waffle dashboard. Metrics have no run ids, model names or users on purpose, because each
new value of a label costs memory in Prometheus.

## Dashboards

Open <http://127.0.0.1:8842> and sign in with `admin` and `admin`. The overview opens first. The menu "Waffle dashboards"
leads to the others.

| Dashboard | Questions it answers |
|---|---|
| Overview | Is everything up? What runs, waits or fails? Is storage filling up? |
| HTTP API | Which routes are slow or fail? Does somebody guess passwords? |
| Runs | How many runs wait, how do they end, and was telemetry lost? |
| Model requests | How often do providers fail, why, how slow are they, and what do they cost? |
| Performance | How long until a model starts to answer, how fast does it write, and where do trials spend their time? |
| Judging and grading | Do judges fail? Which graders find the most failures or take the longest? |
| Runners | Are runners connected, and do runs wait for one? |
| Database and storage | How large is the data and how fast does it grow? Do background jobs keep up? |
| Logs | What did the server write? Which requests were slow? |

Every panel has an "i" beside its title that explains it. The panels about models and trials count only runs that the
server does itself. A run on a [runner](RUNNER.md) happens in another process, so its requests appear in the Waffle
dashboard, while the run is running, but not here. Attempts to enroll a runner that failed or were limited are in the
audit log (`runnerEnrollFailed`, `runnerEnrollLimited`) and in the log of the server.

Counts can be a little low after a start. Prometheus reads the numbers every 10 seconds and sees only changes between two
readings. What happens before the first reading of a new kind of value is missing. Results in Waffle are not affected.

In the log, open a line to see its details. If it was written during a request, it has a link to the trace. In a trace,
the button beside a span leads back to the log.

The files in `assets/grafana/` are the source of the dashboards, and Grafana reloads them when they change. It cannot save
over them. To keep a change, save a copy under another name, or export the dashboard as JSON into that folder. The test
suite `ServerGrafana` fails when a query asks for a metric, label or value that the server does not have.

## What the server sends

```
server  <-- reads /metrics every 10 s --  Prometheus --+
   |                                                   |
   +-- traces and logs (OTLP) --> collector --> Tempo -+--> Grafana
                                          \--> Loki  --+
```

| Setting | Default | Meaning |
|---|---|---|
| `metrics.enabled` | `true` | Whether `GET /metrics` answers. |
| `metrics.sampleSeconds` | `15` | Seconds between two counts of runs, jobs, runners and storage. 1 to 3600. |
| `metrics.otlpEndpoint` | empty | Address of an OpenTelemetry collector, such as `http://127.0.0.1:4317`. Empty sends nothing. |
| `metrics.otlpProtocol` | `grpc` | `grpc`, usually port 4317, or `http`, usually port 4318. |
| `metrics.otlpMetrics` | `true` | Send metrics to the collector. |
| `metrics.otlpTraces` | `true` | Send traces to the collector. |
| `metrics.otlpLogs` | `true` | Send log lines to the collector. |

The Docker stack sets the endpoint and turns `metrics.otlpMetrics` off, because Prometheus reads them directly. Changes of
the OTLP settings need a restart of the server. If the collector is away, the server works on; telemetry of that time can
be lost. Log lines are also written to the output of the container: `docker compose logs server`.

`/metrics` needs no sign-in. It shows counts, routes and versions, but no names, ids or content. If the server is open to
others and you do not want that, turn it off or block the path in your proxy.

Prompts, answers and API keys are not in traces or logs. Values that look like keys are masked in log lines before they
are sent.

## Metrics

These come from the server:

| Metric | Labels | Meaning |
|---|---|---|
| `waffle_runs_current` | `state` | Runs that have not ended. |
| `waffle_runs_limit` | | Runs that may be in progress at the same time. |
| `waffle_runs_ended_total` | `state` | Runs that ended. |
| `waffle_runs_telemetry_incomplete_total` | | Runs that ended with telemetry missing. |
| `waffle_run_wait_seconds` | | From the creation of a run to its first start. |
| `waffle_run_duration_seconds` | `state` | From the first start of a run to its end. |
| `waffle_model_requests_active`, `_waiting`, `_limit` | | Places for model requests of the server's own runs. |
| `waffle_jobs_current` | `state` | Background jobs that wait or run. |
| `waffle_jobs_ended_total` | `kind`, `state` | Background jobs that ended. |
| `waffle_runners_current` | `state` | Runners that are online, offline or revoked. |
| `waffle_database_size_bytes` | | Size of the database. |
| `waffle_content_size_bytes`, `waffle_content_limit_bytes` | | Captured content and its limit. |
| `waffle_http_requests_total` | `method`, `route`, `status` | API requests. |
| `waffle_http_duration_seconds` | `method`, `route` | Duration of API requests. |
| `waffle_http_active` | | API requests in progress. |
| `waffle_logins_total` | `outcome` | Sign-ins: `success`, `failure` or `limited`. |
| `waffle_events_subscribers` | | Clients that receive live events. |
| `waffle_history_dropped` | | Entries of the request history that were lost. |
| `waffle_build` | `version` | Always 1. |

The metrics about model requests, tokens, cost, trials and checks come from the library and are listed in
[TELEMETRY.md](TELEMETRY.md). In `/metrics`, counters have `_total` at the end of their names. The endpoint also has the
metrics of the web server (`http_server_*`, `watson_*`) and of .NET (`dotnet_*`).

## Use your own tools

To use a Prometheus you already have, let it read the server:

```yaml
scrape_configs:
  - job_name: waffle-server
    static_configs: [{ targets: ["waffle.example.com:8840"] }]
```

Keep the job name, because the queries of the dashboards ask for it. Import the files from `assets/grafana/` into your
Grafana. The dashboards look for data sources with the uids `prometheus`, `tempo` and `loki`. For traces and logs, set
`metrics.otlpEndpoint` to your collector.

## Nothing to see?

1. Look at "Monitoring services" on the overview. A service that is down has a log: `docker compose logs loki`.
2. Ask the server: `curl http://127.0.0.1:8840/metrics`.
3. Panels about models stay empty until a run has used a model. Time to first output needs a run with the setting
   `streaming`, and cost needs prices.
4. Check the time range at the top right of Grafana.
