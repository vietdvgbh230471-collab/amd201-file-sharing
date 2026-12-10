export function formatBytes(bytes) {
  if (bytes == null) return ''
  const units = ['B', 'KB', 'MB', 'GB']
  let i = 0
  let n = bytes
  while (n >= 1024 && i < units.length - 1) {
    n /= 1024
    i++
  }
  return `${n.toFixed(i === 0 ? 0 : 1)} ${units[i]}`
}

/**
 * The backend stores UTC DateTime. Some databases drop the "Z" when reading it back,
 * and JS would then treat it as local time, so add it when no timezone is present.
 */
export function parseUtc(iso) {
  if (!iso) return null
  return new Date(/[zZ]|[+-]\d\d:?\d\d$/.test(iso) ? iso : `${iso}Z`)
}

export const formatDate = (iso) => (iso ? parseUtc(iso).toLocaleString() : '')

export const isPast = (iso) => Boolean(iso) && parseUtc(iso) <= new Date()

export function timeLeft(iso) {
  if (!iso) return 'Never expires'
  const ms = parseUtc(iso) - new Date()
  if (ms <= 0) return 'Expired'
  const min = Math.ceil(ms / 60000)
  if (min < 60) return `${min} min left`
  const h = Math.floor(min / 60)
  if (h < 24) return `${h} h left`
  return `${Math.floor(h / 24)} day(s) left`
}

export const shareUrl = (code) => `${window.location.origin}/f/${code}`

export async function copyText(text) {
  try {
    await navigator.clipboard.writeText(text)
    return true
  } catch {
    return false // clipboard can be blocked on http or without user gesture
  }
}

export function fileIcon(mime = '') {
  if (mime.startsWith('image/')) return '🖼️'
  if (mime.startsWith('video/')) return '🎬'
  if (mime.startsWith('audio/')) return '🎵'
  if (mime === 'application/pdf') return '📕'
  if (/zip|rar|7z|tar|gzip/.test(mime)) return '🗜️'
  if (mime.startsWith('text/')) return '📄'
  return '📦'
}

/** Saves a Blob to disk with the given file name. */
export function saveBlob(blob, filename) {
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = filename
  document.body.appendChild(a)
  a.click()
  a.remove()
  setTimeout(() => URL.revokeObjectURL(url), 10_000)
}
