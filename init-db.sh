#!/bin/sh
# Инициализация Postgres при старте контейнера.
#
# Запускается и для пустого (нового) volume, и для существующего.
# Гарантирует, что роль taskmanager существует и её пароль совпадает с тем,
# что получает backend. Идемпотентно: повторный запуск не вредит.
set -eu

APP_USER="taskmanager"
APP_DB="taskmanager"
APP_PASSWORD="qzIxQKu22LFmj2avz22avGMytVXPtsZh"

# Внутри entrypoint PostgreSQL доступен по unix-сокету без пароля.
psql_do() {
  psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname postgres -q "$@"
}

echo "[init-db] проверяю роль ${APP_USER} и БД ${APP_DB}"

# 1) Роль: создать, если нет
if ! psql_do -tAc "SELECT 1 FROM pg_roles WHERE rolname = '${APP_USER}'" | grep -q 1; then
  echo "[init-db] создаю роль ${APP_USER}"
  psql_do -c "CREATE ROLE ${APP_USER} WITH LOGIN PASSWORD '${APP_PASSWORD}'"
fi

# 2) Пароль: всегда выравниваем под значение из compose
psql_do -c "ALTER ROLE ${APP_USER} WITH LOGIN PASSWORD '${APP_PASSWORD}'"

# 3) База: создать, если нет
if ! psql_do -tAc "SELECT 1 FROM pg_database WHERE datname = '${APP_DB}'" | grep -q 1; then
  echo "[init-db] создаю БД ${APP_DB}"
  psql_do -c "CREATE DATABASE ${APP_DB} OWNER ${APP_USER}"
fi

# 4) Права на схему public (для Postgres 15+ владелец public — pg_database_owner,
#    но даём явно, чтобы EF-миграции не упирались в permission denied)
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$APP_DB" -q \
  -c "GRANT ALL ON SCHEMA public TO ${APP_USER}"
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$APP_DB" -q \
  -c "ALTER SCHEMA public OWNER TO ${APP_USER}"

echo "[init-db] готово: роль и БД ${APP_DB} настроены"
