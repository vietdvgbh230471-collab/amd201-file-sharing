import { useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, BLOCKED_EXTENSIONS, DOWNLOAD_LIMITS, EXPIRY_OPTIONS, MAX_FILE_BYTES } from '../api/index.js'
import CopyField from '../components/CopyField.jsx'
import DropZone from '../components/DropZone.jsx'
import ProgressBar from '../components/ProgressBar.jsx'
import { copyText, formatBytes, shareUrl, timeLeft } from '../format.js'
import { addToHistory } from '../history.js'

const initialOptions = { expiresInMinutes: 1440, maxDownloads: 0, password: '' }

/** Max files in one batch, so one click cannot flood the server. */
const MAX_FILES = 10

/** Same checks as the backend FileValidator, so the user gets feedback before uploading. */
function validate(f) {
  if (f.size === 0) return 'This file is empty.'
  if (f.size > MAX_FILE_BYTES) return `File is ${formatBytes(f.size)}. The limit is 10 MB.`
  if (BLOCKED_EXTENSIONS.test(f.name)) return 'Executable and script files are not allowed.'
  return ''
}

let nextId = 1
const toItem = (file) => ({ id: nextId++, file, error: validate(file), status: 'ready', progress: 0 })

export default function UploadPage() {
  const [items, setItems] = useState([]) // files waiting to upload
  const [options, setOptions] = useState(initialOptions)
  const [uploading, setUploading] = useState(false)
  const [error, setError] = useState('')
  const [results, setResults] = useState([]) // files uploaded in the last batch
  const abort = useRef(null)

  const update = (id, patch) =>
    setItems((list) => list.map((it) => (it.id === id ? { ...it, ...patch } : it)))

  const addFiles = (files) => {
    setResults([])
    setError('')
    setItems((list) => {
      const merged = [...list, ...files.map(toItem)]
      if (merged.length > MAX_FILES) setError(`You can upload at most ${MAX_FILES} files at once.`)
      return merged.slice(0, MAX_FILES)
    })
  }

  const remove = (id) => setItems((list) => list.filter((it) => it.id !== id))

  const valid = items.filter((it) => !it.error)

  /** Uploads the valid files one by one; each file has its own progress bar. */
  const upload = async (e) => {
    e.preventDefault()
    if (!valid.length) return
    setError('')
    setUploading(true)
    abort.current = new AbortController()
    const done = []
    for (const it of valid) {
      if (abort.current.signal.aborted) break
      update(it.id, { status: 'uploading', progress: 0, uploadError: '' })
      try {
        const uploaded = await api.upload(
          { file: it.file, ...options },
          (p) => update(it.id, { progress: p }),
          abort.current.signal,
        )
        addToHistory(uploaded)
        done.push(uploaded)
        update(it.id, { status: 'done', progress: 100 })
      } catch (err) {
        const canceled = err.name === 'CanceledError'
        update(it.id, { status: 'failed', uploadError: canceled ? 'Canceled.' : err.message })
        if (canceled) break
      }
    }
    setUploading(false)
    if (done.length) {
      const copied = await copyText(done.map((f) => shareUrl(f.code)).join('\n'))
      setResults(done.map((f) => ({ ...f, copied })))
      // keep only files that failed or were skipped, so the user can retry them
      setItems((list) =>
        list.filter((it) => it.status !== 'done').map((it) => ({ ...it, status: 'ready', progress: 0 })),
      )
      setOptions(initialOptions)
    } else {
      setItems((list) => list.map((it) => ({ ...it, status: 'ready', progress: 0 })))
    }
  }

  const set =
    (key, parse = (v) => v) =>
    (e) =>
      setOptions({ ...options, [key]: parse(e.target.value) })

  return (
    <div className="stack">
      <form className="card" onSubmit={upload}>
        <h1>Share files</h1>
        <DropZone count={items.length} onFiles={addFiles} disabled={uploading} />

        {items.length > 0 && (
          <ul className="filelist">
            {items.map((it) => (
              <li key={it.id}>
                <div className="row between">
                  <span className="grow break">
                    📎 {it.file.name} <span className="muted small">· {formatBytes(it.file.size)}</span>
                  </span>
                  {it.status === 'done' && <span className="info small">✓ Done</span>}
                  {!uploading && (
                    <button type="button" className="link small" onClick={() => remove(it.id)}>
                      Remove
                    </button>
                  )}
                </div>
                {it.status === 'uploading' && <ProgressBar percent={it.progress} />}
                {(it.error || it.uploadError) && <p className="error small">{it.error || it.uploadError}</p>}
              </li>
            ))}
          </ul>
        )}

        <div className="row">
          <label>
            Expires after
            <select
              value={options.expiresInMinutes}
              onChange={set('expiresInMinutes', Number)}
              disabled={uploading}
            >
              {EXPIRY_OPTIONS.map((o) => (
                <option key={o.value} value={o.value}>
                  {o.label}
                </option>
              ))}
            </select>
          </label>
          <label>
            Download limit
            <select value={options.maxDownloads} onChange={set('maxDownloads', Number)} disabled={uploading}>
              {DOWNLOAD_LIMITS.map((o) => (
                <option key={o.value} value={o.value}>
                  {o.label}
                </option>
              ))}
            </select>
          </label>
          <label className="grow">
            Password (optional)
            <input
              type="password"
              value={options.password}
              onChange={set('password')}
              placeholder="Leave empty for no password"
              autoComplete="new-password"
              disabled={uploading}
            />
          </label>
        </div>
        <div className="muted small">These settings apply to every file in this upload.</div>

        {uploading ? (
          <button type="button" className="secondary" onClick={() => abort.current?.abort()}>
            Cancel
          </button>
        ) : (
          <button type="submit" disabled={!valid.length}>
            {valid.length > 1 ? `Upload ${valid.length} files & get links` : 'Upload & get link'}
          </button>
        )}
        {error && <p className="error">{error}</p>}
      </form>

      {results.length > 0 && (
        <div className="card success">
          <h2>
            ✅ Uploaded {results.length} file(s)!{' '}
            {results[0].copied ? 'Link(s) copied to clipboard.' : 'Copy your link(s):'}
          </h2>
          {results.map((r) => (
            <div key={r.code} className="stack">
              <CopyField value={shareUrl(r.code)} />
              <div className="muted">
                <Link to={`/f/${r.code}`}>{r.originalFilename}</Link> · {formatBytes(r.sizeBytes)} ·{' '}
                {timeLeft(r.expiresAt)}
                {r.maxDownloads ? ` · max ${r.maxDownloads} download(s)` : ''}
                {r.hasPassword ? ' · 🔒 password protected' : ''}
              </div>
            </div>
          ))}
          <div className="row">
            <Link className="button secondary" to="/history">
              My uploads
            </Link>
          </div>
        </div>
      )}
    </div>
  )
}
