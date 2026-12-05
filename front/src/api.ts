import axios from 'axios'

declare global {
  interface Window {
    __API_URL__?: string
  }
}

/**
 * Базовый URL API.
 *
 *  1. `window.__API_URL__` — подставляется в index.html при старте контейнера
 *     (front/docker-entrypoint.d/40-env-config.sh из переменной API_URL).
 *     Позволяет держать ОДИН и тот же образ для разных окружений.
 *  2. `VITE_API_BASE_URL` — вшивается при сборке (например, локально:
 *     front/.env.local → VITE_API_BASE_URL=https://localhost:7172).
 *  3. Пусто → относительные пути `/api/...`, их проксирует nginx.
 */
function resolveBaseUrl(): string {
  const injected = typeof window !== 'undefined' ? window.__API_URL__ : undefined
  // Плейсхолдер не подставлен (запуск без docker-entrypoint) — считаем пустым
  if (injected && !injected.includes('PLACEHOLDER')) return injected.replace(/\/+$/, '')
  return import.meta.env.VITE_API_BASE_URL ?? ''
}

export const api = axios.create({
  baseURL: resolveBaseUrl(),
  headers: { 'Content-Type': 'application/json' },
})

api.interceptors.request.use((config) => {
  const accessToken = localStorage.getItem('accessToken')
  if (accessToken && !config.headers.Authorization) {
    config.headers.Authorization = `Bearer ${accessToken}`
  }
  return config
})

/** Токены хранятся как JSON `{ accessToken, refreshToken }` при регистрации */
export function saveTokenPair(data: { accessToken?: string; refreshToken?: string }): void {
  if (data.accessToken) localStorage.setItem('accessToken', data.accessToken)
  if (data.refreshToken) localStorage.setItem('refreshToken', data.refreshToken)
}

export function clearTokens(): void {
  localStorage.removeItem('accessToken')
  localStorage.removeItem('refreshToken')
}

export default api

export { isAxiosError } from 'axios'
