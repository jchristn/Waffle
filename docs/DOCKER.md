# Waffle in Docker

Waffle tests how language models and agents behave and gives them scores. You can use it from a terminal, or run its
server and work in a browser. This page is about the server. The files in `docker/` start it together with its
dashboard and with tools that show how it is doing.

You need Docker with Compose 2.24 or later, about 4 GB of free disk space, and a checkout of this repository.

The stack runs the images `jchristn77/waffle-server` and `jchristn77/waffle-dashboard` with the tag from
`WAFFLE_IMAGE_TAG` in `docker/.env`. Compose pulls them from Docker Hub and never builds them.

## Start

```sh
docker/start.sh
```

On Windows, run `docker\start.bat`. The first start pulls the images that are missing. When it ends, open <http://127.0.0.1:8841> and
sign in as `admin@waffle` with the password `password`.

The script creates `docker/.env` with two random values: a master key and a database password. The master key encrypts
the API keys that you store in Waffle. **Keep a copy of `docker/.env`.** If the master key is lost, Waffle still starts,
but you must enter every stored API key again.

### Change the password

The default password is written on this page, so anyone who can reach the server knows it. That matters little while the
server listens to your own computer only, which is how it starts. Change it before you open the server to others. In
the dashboard, select your name at the top and then "Change password". With the API:

```sh
token="$(curl -s -H 'Content-Type: application/json' -d '{"email":"admin@waffle","password":"password"}' \
  http://127.0.0.1:8840/api/v1/auth/login | sed 's/.*"token":"\([^"]*\)".*/\1/')"
curl -i -H "Authorization: Bearer $token" -H 'Content-Type: application/json' \
  -d '{"currentPassword":"password","newPassword":"choose your own words"}' http://127.0.0.1:8840/api/v1/auth/password
```

The answer has the status 204. Waffle never forces you to change the password.

### First run

1. Under **Models** > **Secrets**, store the API key of your model provider. A local model needs none.
2. Under **Models**, add the model: its provider, address, key and name. **List models** shows the names that the address offers.
3. Select **New run**, choose the model and a few dimensions, and start.

A model that runs on your own computer has the address `http://host.docker.internal:<port>`. For Ollama, choose the
provider **Ollama**; the form then fills in `http://host.docker.internal:11434/v1`.
Inside a container, `127.0.0.1` means the container itself. On Linux the model must also listen on more than
`127.0.0.1`, for example with `OLLAMA_HOST=0.0.0.0`.

The server container cannot start agent programs such as Claude Code, or commands on your computer. For those, connect a
[runner](RUNNER.md).

## What runs

| Service | Address | What it is for |
|---|---|---|
| `dashboard` | <http://127.0.0.1:8841> | The pages you work with. It passes API calls on to the server. |
| `server` | <http://127.0.0.1:8840> | Runs evaluations and stores results. REST API, live events and MCP. |
| `grafana` | <http://127.0.0.1:8842> | Charts about the server. Sign in with `admin` and `admin`. |
| `prometheus` | <http://127.0.0.1:8843> | Stores the numbers behind the charts for 15 days. |
| `tempo` | <http://127.0.0.1:8844> | Stores traces, the steps of requests and runs, for 7 days. |
| `loki` | <http://127.0.0.1:8845> | Stores the log of the server for 7 days. |
| `otel-collector` | none | Takes traces and logs from the server and passes them to Tempo and Loki. |
| `postgres` | none | The database, only if you choose PostgreSQL. |

[OBSERVABILITY.md](OBSERVABILITY.md) explains the charts. Waffle works without the last six; if one of them stops, runs
go on.

## Settings

Edit `docker/.env`, then run `docker/start.sh` again.

| Setting | Default | Meaning |
|---|---|---|
| `WAFFLE_SECURITY_MASTER_KEY` | created | Encrypts stored API keys. 32 to 1024 characters. |
| `WAFFLE_DATABASE_TYPE` | `sqlite` | `sqlite` or `postgresql`. |
| `COMPOSE_PROFILES` | empty | `postgres` starts the PostgreSQL container. |
| `WAFFLE_DATABASE_PASSWORD` | created | Password of the PostgreSQL container. It is set when its volume is created. |
| `WAFFLE_BIND_ADDRESS` | `127.0.0.1` | Address that the server and dashboard listen on. `0.0.0.0` opens them to your network. |
| `WAFFLE_SERVER_PORT` and five more | 8840 to 8845 | Ports, listed in [PORTS.md](../docker/PORTS.md). |
| `WAFFLE_GRAFANA_USER`, `WAFFLE_GRAFANA_PASSWORD` | `admin` | Sign-in of Grafana. Read only when its volume is created. |
| `WAFFLE_GRAFANA_SIGN_IN` | `admin / admin` | Text beside the Grafana link on the home page. |
| `WAFFLE_IMAGE_TAG` | `v0.2.0` | Tag of the images. |

To set the master key yourself, write it into `docker/.env` before the first start. One way to make one is
`openssl rand -hex 32`. Changing it later makes the stored API keys unreadable, unless you first enter the
old one as `security.previousMasterKey` on the Settings page. [SERVER.md](SERVER.md#master-key) has all the steps.

All other settings are on the **Settings** page of the dashboard. Most apply at once. The page says when one needs a
restart, and can restart the server for you: Compose starts it again, and runs that were in progress go on.

The settings are stored in `waffle.json` in the server's volume. `docker/factory/waffle/waffle.json` holds the ones a new volume
starts with, among them `retention.telemetryDays`, the days that detailed telemetry is kept. You can also give any
setting as an environment variable of the `server` service in `compose.yaml`, for example `WAFFLE_RUNS_MAX_ACTIVE`. A variable wins over the page, which then cannot change that setting.

### Open Waffle to your network

1. Change the password of `admin@waffle`.
2. Set `WAFFLE_BIND_ADDRESS=0.0.0.0` in `docker/.env`.
3. Run `docker/start.sh`.

The connection is not encrypted. Outside a network you trust, put a proxy with HTTPS in front of the dashboard. The proxy
must pass on the `Host` header and WebSocket connections, or live updates do not work. Grafana, Prometheus, Tempo and
Loki stay closed to other computers, because three of them have no sign-in.

The audit log shows the address of the dashboard container for everyone who works in the browser, not the address of
their computer. For the same reason the limit for sign-in attempts counts all of them together.

### PostgreSQL

SQLite is enough for one team. To use PostgreSQL:

```sh
docker/start.sh --postgres
```

On Windows, run `docker\start.bat --postgres`. The script changes the two settings in `docker/.env`, so later starts need
no option. Data does not move between databases. To take a report with you, export it from its run page and import it
again. To go back, set
`WAFFLE_DATABASE_TYPE=sqlite`, empty `COMPOSE_PROFILES` and start again; the SQLite data is still there. The PostgreSQL
container keeps running until you stop it with `docker compose stop postgres` in the folder `docker`.

## Update

```sh
git pull
docker/update.sh
```

This pulls the published images and replaces the containers. Your data stays. Make a backup first. For another version,
change `WAFFLE_IMAGE_TAG` in `docker/.env` before.

To run your own changes instead, build the images with the tag from `docker/.env` and start again. Compose replaces the
containers whose image changed:

```sh
./build-all.sh --local v0.2.0
docker/start.sh
```

## Back up and restore

These commands work in the folder `docker`. The first file holds the settings, the stored content and the SQLite
database. The server must not write in the meantime, so stop it.

```sh
docker compose stop server
docker compose run --rm -T --no-deps --entrypoint tar server czf - -C /app/data . > waffle-data.tar.gz
docker compose start server
```

With PostgreSQL, also save the database, before you start the server again:

```sh
docker compose exec -T postgres pg_dump -U waffle -Fc waffle > waffle-database.dump
```

Keep `docker/.env` with these files. To restore, put `docker/.env` back and run:

```sh
docker compose stop server
docker compose run --rm -T --no-deps --entrypoint sh server -c 'rm -rf /app/data/* && tar xzf - -C /app/data' < waffle-data.tar.gz
docker compose exec -T postgres pg_restore -U waffle -d waffle --clean --if-exists < waffle-database.dump
docker compose start server
```

Leave out the third command if you use SQLite.

## Stop and delete

`docker compose stop` in the folder `docker` stops everything, and `docker/start.sh` starts it again.

To begin again with factory settings, run `docker/factory/reset.sh` or
`docker\factory\reset.bat`. It lists the containers and volumes
it will delete and continues only when you type `RESET`. It touches nothing outside this Compose project. The keys in
`docker/.env` stay.

To remove Waffle, run this in the folder `docker`. It deletes all data without a question:

```sh
docker compose --profile postgres down -v
```

## Problems

| What you see | What to do |
|---|---|
| `required variable WAFFLE_SECURITY_MASTER_KEY is missing` | Start with `docker/start.sh`, which creates the key. |
| An image of Waffle is not found | The tag is not on Docker Hub. Build it with `./build-all.sh --local <tag>`, or change `WAFFLE_IMAGE_TAG`. |
| `port is already allocated` | Another program uses the port. Change it in `docker/.env`. |
| The server restarts again and again | `docker compose logs server` shows the reason, for example a master key that is too short. |
| `The database cannot be reached` with PostgreSQL | `docker compose logs postgres`. If the password in `.env` changed after the first start, put the old one back. |
| A model on this computer cannot be reached | Use `host.docker.internal` instead of `127.0.0.1` in its address. |
| A model on another computer times out, but this computer reaches it | A Docker network may use the same range of addresses, so the request never leaves Docker. Find it with `docker network ls` and `docker network inspect <name>`, and remove it with `docker network rm <name>` if you no longer need it. |
| Grafana does not accept a changed password | The setting counts only for a new volume. Change the password in Grafana. |

## Images

These scripts are in the root of the repository, each as `.sh` and `.bat`:

| Script | Builds |
|---|---|
| `build-server.sh <tag>` | `jchristn77/waffle-server` |
| `build-dashboard.sh <tag>` | `jchristn77/waffle-dashboard` |
| `build-all.sh <tag>` | Both |

They build for amd64 and arm64 and publish to Docker Hub with your tag and `latest`. With `--local` before the tag they
build for your computer only and publish nothing. `BUILDER` and `PLATFORMS` choose another builder and other platforms.

Both images run without root rights. Neither contains a Docker client, an agent or a
sign-in of one.

You can also run the server image alone. It keeps everything in one volume. Its factory settings send traces and logs to
a collector that does not exist here, so this example turns that off:

```sh
docker run -d --name waffle -p 127.0.0.1:8840:8840 -v waffle-data:/app/data \
  -e WAFFLE_SECURITY_MASTER_KEY="$(openssl rand -hex 32)" \
  -e WAFFLE_METRICS_OTLP_TRACES=false -e WAFFLE_METRICS_OTLP_LOGS=false \
  jchristn77/waffle-server:v0.2.0
```
