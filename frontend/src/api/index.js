import { realApi } from './client.js'
import { mockApi } from './mock.js'

export const USE_MOCK = import.meta.env.VITE_USE_MOCK === 'true'
export const api = USE_MOCK ? mockApi : realApi

/** Must match FileValidator.MaxFileSizeBytes on the backend. */
export const MAX_FILE_BYTES = 10 * 1024 * 1024
export const BLOCKED_EXTENSIONS = /\.(exe|bat|cmd|sh|msi|vbs|ps1|scr|com|pif|dll)$/i
export const PREVIEWABLE = ['image/jpeg', 'image/png', 'image/gif', 'image/webp']

/** Sent as expiresInMinutes. 0 = never expires. */
export const EXPIRY_OPTIONS = [
  { value: 60, label: '1 hour' },
  { value: 1440, label: '1 day' },
  { value: 10080, label: '7 days' },
  { value: 0, label: 'Never' },
]

/** Sent as maxDownloads. 0 = unlimited. */
export const DOWNLOAD_LIMITS = [
  { value: 0, label: 'Unlimited' },
  { value: 1, label: '1 download' },
  { value: 5, label: '5 downloads' },
  { value: 10, label: '10 downloads' },
  { value: 50, label: '50 downloads' },
]
