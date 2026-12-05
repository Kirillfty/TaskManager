#!/usr/bin/env bash
# ── Деплой TaskManager на сервер из готовых образов GHCR ────────────────
# Запускать НА СЕРВЕРЕ. Один файл — ничего больше не нужно:
#
#   bash deploy.sh                  # развернуть
#   bash deploy.sh --tag sha-abc123 # конкретная сборка
#   bash deploy.sh --status         # состояние
#   bash deploy.sh --logs           # логи бэкенда
#
# Дважды безопасен: повторный запуск не трогает существующий .env
# и не удаляет volume с БД.
set -euo pipefail

APP_DIR="${APP_DIR:-/opt/taskmanager}"
GHCR_OWNER="${GHCR_OWNER:-kirillfty}"
IMAGE_TAG="${IMAGE_TAG:-latest}"
FRONT_PORT="${FRONT_PORT:-80}"

say() { printf '\033[1;36m[deploy]\033[0m %s\n' "$*"; }
die() { printf '\033[1;31m[deploy]\033[0m %s\n' "$*" >&2; exit 1; }

case "${1:-}" in
  --status) cd "$APP_DIR" && exec docker compose ps ;;
  --logs)   cd "$APP_DIR" && exec docker compose logs -f --tail=100 backend ;;
  --tag)    IMAGE_TAG="${2:?--tag требует значение}"; shift 2 ;;
esac

# ── Предпосылки ─────────────────────────────────────────────────────────
command -v docker >/dev/null || die "Docker не установлен: curl -fsSL https://get.docker.com | sh"
docker compose version >/dev/null 2>&1 || die "Нет плагина docker compose"
docker info >/dev/null 2>&1 || die "Демон Docker не отвечает (нужен root/группа docker)"

mkdir -p "$APP_DIR"
cd "$APP_DIR"

# ── .env: создаётся один раз со случайными секретами ────────────────────
if [ ! -f .env ]; then
  say "Создаю .env со случайными паролями"
  cat > .env <<EOF
POSTGRES_DB=taskmanager
POSTGRES_USER=taskmanager
POSTGRES_PASSWORD=$(openssl rand -base64 32 | tr -dc 'A-Za-z0-9' | cut -c1-32)
JWT_ISSUER=web_api
JWT_AUDIENCE=web_service
JWT_KEY=$(openssl rand -base64 48 | tr -d '\n')
GHCR_OWNER=${GHCR_OWNER}
IMAGE_TAG=${IMAGE_TAG}
FRONT_PORT=${FRONT_PORT}
ALLOWED_HOSTS=*
API_URL=
CORS_ORIGINS=
ENABLE_SWAGGER=false
EOF
  chmod 600 .env
else
  say ".env уже есть — оставляю как есть"
fi

# ── compose-файл: скачивается из репозитория ────────────────────────────
if [ ! -f docker-compose.yml ]; then
  say "Скачиваю docker-compose.deploy.yml"
  curl -fsSL "https://raw.githubusercontent.com/${GHCR_OWNER}/TaskManager/main/docker-compose.deploy.yml" \
    -o docker-compose.yml || die "Не удалось скачать compose (репозиторий приватный?) — положите файл вручную"
fi

# Позволяет переопределить тег, не трогая .env
if [ "$IMAGE_TAG" != "latest" ]; then
  sed -i.bak "s/^IMAGE_TAG=.*/IMAGE_TAG=${IMAGE_TAG}/" .env && rm -f .env.bak
fi

# ── Запуск ──────────────────────────────────────────────────────────────
say "Тяну образы ghcr.io/${GHCR_OWNER}/taskmanager-{api,front}:${IMAGE_TAG}"
if ! docker compose pull 2>/dev/null; then
  cat <<EOF
[deploy] Не удалось скачать образы. Чаще всего это одно из двух:
  1) workflow ещё не собрал образы — проверьте вкладку Actions в GitHub;
  2) пакеты приватные — выполните:
       echo "<PAT с read:packages>" | docker login ghcr.io -u ${GHCR_OWNER} --password-stdin
EOF
  exit 1
fi

say "Поднимаю стек"
docker compose up -d --remove-orphans

# ── Проверка готовности ─────────────────────────────────────────────────
say "Жду готовности (до 120 c)"
for i in $(seq 1 40); do
  if curl -fsS "http://127.0.0.1:${FRONT_PORT}/healthz" >/dev/null 2>&1; then
    say "nginx отвечает"
    break
  fi
  sleep 3
  [ "$i" = 40 ] && { docker compose ps; die "Стек не поднялся — смотрите: docker compose logs"; }
done

if curl -fsS "http://127.0.0.1:${FRONT_PORT}/health/ready" >/dev/null 2>&1; then
  say "БД готова, миграции применены"
else
  say "ВНИМАНИЕ: /health/ready не ответил — проверьте: docker compose logs backend"
fi

PUBLIC_IP="$(curl -fsS -m 5 https://api.ipify.org 2>/dev/null || hostname -I 2>/dev/null | awk '{print $1}')"
printf '\n\033[1;32mГотово:\033[0m http://%s%s\n\n' "${PUBLIC_IP:-<IP-сервера>}" \
  "$([ "$FRONT_PORT" = 80 ] || echo ":${FRONT_PORT}")"
docker compose ps
