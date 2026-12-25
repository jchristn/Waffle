# The Waffle dashboard: static files and a proxy to the server, so that the browser talks to one address.
# Build from this folder:
#   docker build -t jchristn77/waffle-dashboard:v0.2.0 dashboard
# The files are the same for every processor, so they are built once on the computer that builds.
FROM --platform=$BUILDPLATFORM node:24.24.0-alpine AS build
WORKDIR /dashboard
# Browsers for the end-to-end tests are not needed here.
ENV PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD=1
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
RUN npm run build

FROM nginxinc/nginx-unprivileged:1.30.6-alpine
# WAFFLE_SERVER_URL is where nginx finds the server. The other addresses become links on the home page; empty ones do not.
ENV WAFFLE_SERVER_URL=http://server:8840 \
    WAFFLE_GRAFANA_URL= \
    WAFFLE_GRAFANA_SIGN_IN= \
    WAFFLE_PROMETHEUS_URL= \
    WAFFLE_TEMPO_URL= \
    WAFFLE_LOKI_URL= \
    NGINX_ENTRYPOINT_LOCAL_RESOLVERS=1
COPY docker/default.conf.template /etc/nginx/templates/default.conf.template
COPY --chmod=755 docker/40-waffle-config.sh /docker-entrypoint.d/40-waffle-config.sh
COPY --from=build /dashboard/dist/ /usr/share/nginx/html/
EXPOSE 8080
HEALTHCHECK --interval=5s --timeout=5s --retries=2 --start-period=10s CMD ["curl", "-fsS", "-o", "/dev/null", "http://127.0.0.1:8080/healthz"]
