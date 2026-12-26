<p align="center">
  <img src="https://raw.githubusercontent.com/jchristn/Waffle/main/assets/logo.png" alt="Waffle logo" width="160" />
</p>

# Waffle

Waffle tests how language models and agents behave, and scores them. It runs evaluations against model endpoints and
coding agents, keeps every prompt, answer and check, and compares results over time.

[Source, documentation and issues](https://github.com/jchristn/Waffle)

| Image | What it is |
|---|---|
| [`jchristn77/waffle-server`](https://hub.docker.com/r/jchristn77/waffle-server) | The server: REST API, live events and MCP on port 8840 |
| [`jchristn77/waffle-dashboard`](https://hub.docker.com/r/jchristn77/waffle-dashboard) | The web interface on port 8080, in 12 languages |

Both images run without root rights on amd64 and arm64. Use the same tag for both. Waffle 0.2.0 is alpha software.

| Tag | Meaning |
|---|---|
| `v0.2.0` | Version 0.2.0 |
| `latest` | The newest published version |

## Start

Save this as `compose.yaml`:

```yaml
name: waffle
services:
  server:
    image: jchristn77/waffle-server:v0.2.0
    ports: ["127.0.0.1:8840:8840"]
    environment:
      WAFFLE_SECURITY_MASTER_KEY: ${WAFFLE_SECURITY_MASTER_KEY:?Create a key first}
      # No telemetry collector runs beside this small stack.
      WAFFLE_METRICS_OTLP_TRACES: "false"
      WAFFLE_METRICS_OTLP_LOGS: "false"
    volumes: ["server-data:/app/data"]
    extra_hosts: ["host.docker.internal:host-gateway"]
  dashboard:
    image: jchristn77/waffle-dashboard:v0.2.0
    ports: ["127.0.0.1:8841:8080"]
    environment:
      WAFFLE_API_UPSTREAM: http://server:8840
    depends_on:
      server:
        condition: service_healthy
volumes:
  server-data:
```

Create a key and start it:

```sh
echo "WAFFLE_SECURITY_MASTER_KEY=$(openssl rand -hex 32)" > .env
docker compose up -d --wait
```

Open <http://127.0.0.1:8841> and sign in as `admin@waffle` with the password `password`. Change the password before you
let other computers reach the server.

Keep a copy of `.env`. The key encrypts the API keys that you store in Waffle, and they cannot be read without it.

A model that runs on the same computer, such as Ollama, is reached as `http://host.docker.internal:<port>`.

The repository also has a stack with Prometheus, Grafana, Tempo and Loki in its folder `docker`.

## Settings

| Variable | Image | Meaning |
|---|---|---|
| `WAFFLE_SECURITY_MASTER_KEY` | server | Required. 32 to 1024 characters. Encrypts stored API keys. |
| `WAFFLE_DATABASE_TYPE` | server | `sqlite` (default, in the volume) or `postgresql` |
| `WAFFLE_DATABASE_HOSTNAME`, `_NAME`, `_USERNAME`, `_PASSWORD` | server | Connection to PostgreSQL |
| `WAFFLE_API_UPSTREAM` | dashboard | Address of the server |

The server keeps its settings and data in `/app/data`. Give that folder a volume. `GET /ready` says whether it is ready.

## License

MIT
