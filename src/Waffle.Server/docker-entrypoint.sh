#!/bin/sh
# Start the server. A new data volume gets the factory settings first; after that the settings belong to the server,
# which changes them when somebody saves the settings page.
set -eu
# Nobody else reads the database, the settings or stored content.
umask 077
settings="${WAFFLE_SETTINGS:-/app/data/waffle.json}"
export WAFFLE_SETTINGS="$settings"
if [ ! -e "$settings" ]; then
  cp /app/factory/waffle.json "$settings.new"
  mv "$settings.new" "$settings"
  echo "Wrote the factory settings to $settings"
fi
exec dotnet /app/Waffle.Server.dll "$@"
