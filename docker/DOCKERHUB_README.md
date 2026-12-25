# Waffle

Waffle tests how language models and agents behave, and scores them. It runs evaluations against model endpoints, keeps
every prompt, answer and check, and compares results over time.

- `jchristn77/waffle-server` is the server: REST API, live events and MCP on port 8840.
- `jchristn77/waffle-dashboard` is the web interface on port 8080. `WAFFLE_API_UPSTREAM` tells it where the server is.

Both images run without root rights on amd64 and arm64.

The easiest start is the Compose stack in the repository, which also has Prometheus, Grafana, Tempo and Loki:

```sh
git clone https://github.com/jchristn/waffle
waffle/docker/start.sh
```

Then open <http://127.0.0.1:8841> and sign in as `admin@waffle` with the password `password`. Change the password before
you let other computers reach the server.

The server needs a volume for `/app/data` and `WAFFLE_SECURITY_MASTER_KEY`, a random text of at least 32 characters that
encrypts stored API keys. Keep a copy of it. `docs/DOCKER.md` in the repository explains all settings.
