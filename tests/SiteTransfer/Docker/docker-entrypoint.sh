#!/bin/sh
set -eu

mkdir -p /data/db /data/media /data/keys /data/umbraco /app/wwwroot /app/umbraco

if [ ! -L /app/wwwroot/media ]; then
  rm -rf /app/wwwroot/media
  ln -s /data/media /app/wwwroot/media
fi

if [ ! -L /app/umbraco/Data ]; then
  rm -rf /app/umbraco/Data
  ln -s /data/umbraco /app/umbraco/Data
fi

chown -R app:app /data /app/wwwroot /app/umbraco

exec gosu app dotnet UMBFY.Umbraco.Web.dll
