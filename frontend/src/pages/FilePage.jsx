import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api, PREVIEWABLE } from '../api/index.js'
import CopyField from '../components/CopyField.jsx'
import ProgressBar from '../components/ProgressBar.jsx'
import { fileIcon, formatBytes, formatDate, saveBlob, shareUrl, timeLeft } from '../format.js'

const ERROR_TITLES = {
  404: 'File not found',
  410: 'This link is no longer available',
}

const apiBase = import.meta.env.VITE_API_URL || ''

export default function FilePage() {
  const { code } = useParams()
  const [state, setState] = useState({ code: null, info: null, error: null })
  const [password, setPassword] = useState('')
  const [blob, setBlob] = useState(null) // { blob, url } once downloaded
  const [progress, setProgress] = useState(null)
  const [actionError, setActionError] = useState('')

  useEffect(() => {
    let cancelled = false
    api
      .info(code)
      .then((info) => !cancelled && setState({ code, info, error: null }))
      .catch((error) => !cancelled && setState({ code, info: null, error }))
    return () => {
      cancelled = true
    }
  }, [code])

  // Free the object URL when leaving the page or downloading another file.
  useEffect(() => () => blob && URL.revokeObjectURL(blob.url), [blob])

  if (state.code !== code) return <p className="muted center">Loading…</p>

  if (state.error) {
    return (
      <div className="card center">
        <div className="huge">{state.error.status === 410 ? '⌛' : '🔍'}</div>
        <h1>{ERROR_TITLES[state.error.status] ?? 'Something went wrong'}</h1>
        <p className="muted">{state.error.message}</p>
        <Link className="button" to="/">
          Upload a new file
        </Link>
      </div>
    )
  }

  const { info } = state
  const isImage = PREVIEWABLE.includes(info.mimeType)
  const left = info.maxDownloads ? info.maxDownloads - info.downloadCount : null
  const busy = progress !== null

  /**
   * Fetches the bytes once (the server counts it as one download). After that, the preview and
   * the Save button reuse the same Blob, so viewing an image and saving it costs only one download.
   */
  const fetchFile = async () => {
    if (blob) return blob
    setActionError('')
    setProgress(0)
    try {
      const data = await api.download(code, info.hasPassword ? password : undefined, setProgress)
      const next = { blob: data, url: URL.createObjectURL(data) }
      setBlob(next)
      setState((s) => ({ ...s, info: { ...s.info, downloadCount: s.info.downloadCount + 1 } }))
      return next
    } catch (err) {
      if (err.status === 401) setActionError('Wrong password, please try again.')
      else if (err.status === 404 || err.status === 410) setState({ code, info: null, error: err })
      else setActionError(err.message)
      return null
    } finally {
      setProgress(null)
    }
  }

  const download = async () => {
    const file = await fetchFile()
    if (file) saveBlob(file.blob, info.originalFilename)
  }

  const locked = info.hasPassword && !blob

  return (
    <div className="card">
      <div className="file-head">
        <div className="huge">{fileIcon(info.mimeType)}</div>
        <div className="grow">
          <h1 className="break">{info.originalFilename}</h1>
          <div className="muted">
            {formatBytes(info.sizeBytes)} · {info.mimeType} · uploaded {formatDate(info.createdAt)}
          </div>
          <div className="muted">
            ⏱ {timeLeft(info.expiresAt)} · ⬇️ {info.downloadCount}
            {info.maxDownloads ? ` / ${info.maxDownloads}` : ''} downloads
            {left !== null && left <= 3 && <span className="warn-text"> · only {left} left</span>}
          </div>
        </div>
      </div>

      {locked ? (
        <form
          className="lock"
          onSubmit={(e) => {
            e.preventDefault()
            fetchFile()
          }}
        >
          <div className="big">🔒 This file is password-protected</div>
          <input
            type="password"
            placeholder="Enter password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            autoFocus
          />
          <button type="submit" disabled={!password || busy}>
            {busy ? 'Checking…' : 'Unlock'}
          </button>
        </form>
      ) : (
        isImage && (
          <div className="preview">
            {blob ? (
              <img src={blob.url} alt={info.originalFilename} />
            ) : info.thumbnailUrl ? (
              // Optional: if the backend adds a thumbnail endpoint, show it without spending a download.
              <img
                src={apiBase + info.thumbnailUrl}
                alt={`Preview of ${info.originalFilename}`}
                className="thumb"
              />
            ) : null}
            {!blob && (
              <button type="button" className="secondary" onClick={fetchFile} disabled={busy}>
                👁 Show image{info.maxDownloads ? ' (uses 1 download)' : ''}
              </button>
            )}
          </div>
        )
      )}

      {busy && <ProgressBar percent={progress} label="Downloading" />}

      {!locked && (
        <div className="row">
          <button type="button" onClick={download} disabled={busy}>
            ⬇️ {blob ? 'Save file' : 'Download'}
          </button>
        </div>
      )}
      {actionError && <p className="error">{actionError}</p>}

      <div>
        <div className="muted small">Share link</div>
        <CopyField value={shareUrl(info.code)} />
      </div>
    </div>
  )
}
