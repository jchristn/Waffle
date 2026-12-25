# shellcheck shell=bash
# Functions for the scripts in docker/. They read and change docker/.env.

# value <name>: the last value of a setting, without quotes.
value() {
  sed -n "s/^$1=//p" .env | tail -n 1 | tr -d "\"'\r" | sed -E 's/^[[:space:]]+//; s/[[:space:]]+$//'
}

# store <name> <value>: change a setting or add it. The value holds only letters, digits and - _ . characters.
store() {
  if grep -q "^$1=" .env; then
    sed "s/^$1=.*/$1=$2/" .env > .env.new
  else
    { cat .env; printf '%s=%s\n' "$1" "$2"; } > .env.new
  fi
  chmod 600 .env.new
  mv .env.new .env
}

random() {
  head -c 32 /dev/urandom | od -An -tx1 | tr -d ' \n'
}

# prepare: create .env on first use and fill in empty keys.
prepare() {
  [ -f .env ] || (umask 077 && cp .env.example .env)
  local key
  for key in WAFFLE_SECURITY_MASTER_KEY WAFFLE_DATABASE_PASSWORD; do
    if [ -z "$(value "$key")" ]; then
      store "$key" "$(random)"
      echo "Created $key in docker/.env."
    fi
  done
}
