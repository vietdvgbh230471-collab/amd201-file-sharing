// Upload history kept in this browser's localStorage (no login in this app).
const KEY = 'amd201.uploads'

export function loadHistory() {
  try {
    const list = JSON.parse(localStorage.getItem(KEY)) ?? []
    return Array.isArray(list) ? list : []
  } catch {
    return []
  }
}

const save = (list) => localStorage.setItem(KEY, JSON.stringify(list))

/** @param {object} file FileResponseDto returned by POST /files */
export function addToHistory(file) {
  const entry = {
    code: file.code,
    originalFilename: file.originalFilename,
    mimeType: file.mimeType,
    sizeBytes: file.sizeBytes,
    hasPassword: file.hasPassword,
    maxDownloads: file.maxDownloads,
    createdAt: file.createdAt,
    expiresAt: file.expiresAt,
  }
  save([entry, ...loadHistory().filter((h) => h.code !== file.code)].slice(0, 100))
}

export const removeFromHistory = (code) => save(loadHistory().filter((h) => h.code !== code))

export const clearHistory = () => localStorage.removeItem(KEY)
