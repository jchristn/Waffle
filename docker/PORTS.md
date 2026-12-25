# Ports

Each port is open on `127.0.0.1` only, and each one can be changed in `docker/.env`.

| Port | Service | Setting | Open to other computers |
|---|---|---|---|
| 8840 | Server: REST API, events, MCP | `WAFFLE_SERVER_PORT` | with `WAFFLE_BIND_ADDRESS=0.0.0.0` |
| 8841 | Dashboard | `WAFFLE_DASHBOARD_PORT` | with `WAFFLE_BIND_ADDRESS=0.0.0.0` |
| 8842 | Grafana | `WAFFLE_GRAFANA_PORT` | never |
| 8843 | Prometheus | `WAFFLE_PROMETHEUS_PORT` | never |
| 8844 | Tempo | `WAFFLE_TEMPO_PORT` | never |
| 8845 | Loki | `WAFFLE_LOKI_PORT` | never |

PostgreSQL (5432) and the OpenTelemetry collector (4317 for gRPC, 4318 for HTTP) are reachable only from the other
containers of the stack.
