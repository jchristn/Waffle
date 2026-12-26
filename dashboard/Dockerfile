# Waffle dashboard. Serves the built page and passes API calls to the Waffle server, so the browser uses one origin.
#   docker build -t waffle-dashboard dashboard
#   docker run -p 8841:8080 -e WAFFLE_API_UPSTREAM=http://waffle-server:8840 waffle-dashboard

FROM node:24.21.0-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
# Types are checked by `npm run check`, which needs the tests and the mock API. Neither is copied into this image.
RUN npx vite build && node scripts/check-dist.mjs

FROM nginxinc/nginx-unprivileged:1.30.6-alpine
LABEL org.opencontainers.image.title="Waffle dashboard" \
      org.opencontainers.image.description="Web interface of Waffle, which tests how language models and agents behave, and scores them." \
      org.opencontainers.image.source="https://github.com/jchristn/Waffle" \
      org.opencontainers.image.licenses="MIT"
ENV WAFFLE_API_UPSTREAM="http://waffle-server:8840" \
    NGINX_ENVSUBST_FILTER="^WAFFLE_"
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist/ /usr/share/nginx/html/
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --retries=3 CMD wget -q -O /dev/null http://127.0.0.1:8080/nginx-health || exit 1
