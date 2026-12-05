# syntax=docker/dockerfile:1

# ── Этап сборки ─────────────────────────────────────────────────────────
FROM node:24-alpine AS build
WORKDIR /app

# Кешируемый слой зависимостей
COPY front/package.json front/package-lock.json ./
RUN npm ci --no-audit --no-fund

COPY front/ ./
# Сборка напрямую через vite (без type-check, он уже гоняется отдельным шагом CI)
RUN npx vite build --outDir dist

# ── Этап раздачи ────────────────────────────────────────────────────────
FROM nginx:1.27-alpine AS runtime

# Конфиг как шаблон: при старте подставляется $BACKEND_UPSTREAM
COPY front/nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist /usr/share/nginx/html

# Подстановка API_URL в index.html при старте (однообразность окружений)
COPY front/docker-entrypoint.d/40-env-config.sh /docker-entrypoint.d/40-env-config.sh
RUN chmod +x /docker-entrypoint.d/40-env-config.sh

ENV BACKEND_UPSTREAM=http://backend:8080 \
    # Пусто = фронт ходит на относительный /api/, проксируется nginx
    API_URL= \
    NGINX_ENTRYPOINT_QUIET_LOGS=1

EXPOSE 80

HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD wget -q --spider http://127.0.0.1/healthz || exit 1
