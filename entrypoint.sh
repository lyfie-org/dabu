#!/bin/sh
set -eu

data_dir="${DABU_DATA_DIR:-/data}"

if [ "$(id -u)" != "0" ]; then
    exec dotnet Dabu.Api.dll "$@"
fi

uid="${PUID:-1000}"
gid="${PGID:-1000}"

mkdir -p "$data_dir"
if [ "$(stat -c %u:%g "$data_dir")" != "$uid:$gid" ]; then
    chown -R "$uid:$gid" "$data_dir"
fi

exec su-exec "$uid:$gid" dotnet Dabu.Api.dll "$@"
