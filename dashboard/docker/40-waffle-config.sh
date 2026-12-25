#!/bin/sh
# Write the links of the home page from the environment. nginx serves the file as /config.json.
set -eu
entries=""
add() {
  name="$1" url="$2" sign_in="${3:-}"
  [ -n "$url" ] || return 0
  case "$url" in
    http://*|https://*) ;;
    *) echo "The address of $name must start with http:// or https://: $url" >&2; exit 1 ;;
  esac
  case "$url$sign_in" in
    *[\"\\]*|*[[:cntrl:]]*) echo "The settings of $name must not contain quotes, backslashes or control characters." >&2; exit 1 ;;
  esac
  entry="{\"name\":\"$name\",\"url\":\"$url\""
  [ -z "$sign_in" ] || entry="$entry,\"signIn\":\"$sign_in\""
  entries="${entries:+$entries,}$entry}"
}
add Grafana "${WAFFLE_GRAFANA_URL:-}" "${WAFFLE_GRAFANA_SIGN_IN:-}"
add Prometheus "${WAFFLE_PROMETHEUS_URL:-}"
add Tempo "${WAFFLE_TEMPO_URL:-}"
add Loki "${WAFFLE_LOKI_URL:-}"
printf '{"services":[%s]}\n' "$entries" > /tmp/waffle-config.json
