import { useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, BLOCKED_EXTENSIONS, DOWNLOAD_LIMITS, EXPIRY_OPTIONS, MAX_FILE_BYTES } from '../api/index.js'
import CopyField from '../components/CopyField.jsx'
import DropZone from '../components/DropZone.jsx'
import ProgressBar from '../components/ProgressBar.jsx'
import { copyText, formatBytes, shareUrl, timeLeft } from '../format.js'
import { addToHistory } from '../history.js'

const initialOptions = { expiresInMinutes: 1440, maxDownloads: 0, password: '' }

/** Same checks as the backend FileValidator, so the user gets feedback before uploading. */
function validate(f) {
  if (f.size === 0) return 'This file is empty.'
  if (f.size > MAX_FILE_BYTES) return `File is ${formatBytes(f.size)}. The limit is 10 MB.`
  if (BLOCKED_EXTENSIONS.test(f.name)) return 'Executable and script files are not allowed.'
  return ''
}

export default function UploadPage() {
  const [file, setFile] = useState(null)
  const [options, setOptions] = useState(initialOptions)
  const [progress, setProgress] = useState(null) // null = not uploading
  const [error, setError] = useState('')
  const [result, setResult] = useState(null)
  const abort = useRef(null)

  const choose = (f) => {
    setResult(null)
    setError(validate(f))
    setFile(f)
  }

  const upload = async (e) => {
    e.preventDefault()
    if (!file || validate(file)) return
    setError('')
    setProgress(0)
    abort.current = new AbortController()
    try {
      const uploaded = await api.upload({ file, ...options }, setProgress, abort.current.signal)
      addToHistory(uploaded)
      const copied = await copyText(shareUrl(uploaded.code))
      setResult({ ...uploaded, copied })
      setFile(null)
      setOptions(initialOptions)
    } catch (err) {
      if (err.name !== 'CanceledError') setError(err.message)
    } finally {
      setProgress(null)
    }
  }

  const uploading = progress !== null
  const set =
    (key, parse = (v) => v) =>
    (e) =>
      setOptions({ ...options, [key]: parse(e.target.value) })

  return (
    <div className="stack">
      <form className="card" onSubmit={upload}>
        <h1>Share a file</h1>
        <DropZone file={file} onFile={choose} disabled={uploading} />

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

        {uploading ? (
          <div className="row">
            <div className="grow">
              <ProgressBar percent={progress} />
            </div>
            <button type="button" className="secondary" onClick={() => abort.current?.abort()}>
              Cancel
            </button>
          </div>
        ) : (
          <button type="submit" disabled={!file || Boolean(validate(file))}>
            Upload & get link
          </button>
        )}
        {error && <p className="error">{error}</p>}
      </form>

      {result && (
        <div className="card success">
          <h2>✅ Uploaded! {result.copied ? 'Link copied to clipboard.' : 'Copy your link:'}</h2>
          <CopyField value={shareUrl(result.code)} initiallyCopied={result.copied} />
          <div className="muted">
            {result.originalFilename} · {formatBytes(result.sizeBytes)} · {timeLeft(result.expiresAt)}
            {result.maxDownloads ? ` · max ${result.maxDownloads} download(s)` : ''}
            {result.hasPassword ? ' · 🔒 password protected' : ''}
          </div>
          <div className="row">
            <Link className="button" to={`/f/${result.code}`}>
              Open file page
            </Link>
            <Link className="button secondary" to="/history">
              My uploads
            </Link>
          </div>
        </div>
      )}
    </div>
  )
}
