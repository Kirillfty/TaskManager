#!/bin/sh
# Подставляет API_URL в index.html при старте контейнера.
# Так один и тот же образ работает и в docker-compose, и в любом
# окружении, где фронт и API живут на разных доменах.
set -eu

INDEX=/usr/share/nginx/html/index.html

if [ ! -f "$INDEX" ]; then
  echo "[env-config] $INDEX не найден" >&2
  exit 0
fi

API_URL="${API_URL:-}"

# Экранируем слэши и амперсанды для sed
ESCAPED=$(printf '%s' "$API_URL" | sed -e 's/[&/\]/\\&/g')

# Плейсхолдер задаётся в index.html как window.__API_URL__ = ''
if grep -q "__API_URL_PLACEHOLDER__" "$INDEX"; then
  sed -i "s|__API_URL_PLACEHOLDER__|${ESCAPED}|g" "$INDEX"
  echo "[env-config] API_URL='${API_URL}'"
else
  echo "[env-config] плейсхолдер не найден — оставляю относительные пути"
fi
