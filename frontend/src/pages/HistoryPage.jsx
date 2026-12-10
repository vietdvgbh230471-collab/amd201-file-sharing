import { useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/index.js'
import { copyText, fileIcon, formatBytes, formatDate, isPast, shareUrl, timeLeft } from '../format.js'
import { clearHistory, loadHistory, removeFromHistory } from '../history.js'

export default function HistoryPage() {
  const [items, setItems] = useState(loadHistory)
  const [message, setMessage] = useState('')

  const remove = async (item) => {
    if (!window.confirm(`Delete "${item.originalFilename}" from the server?`)) return
    try {
      await api.remove(item.code)
      setMessage(`Deleted ${item.originalFilename}.`)
    } catch (err) {
      // 404/410: already gone on the server, just forget it locally.
      if (err.status !== 404 && err.status !== 410) {
        setMessage(err.message)
        return
      }
    }
    removeFromHistory(item.code)
    setItems(loadHistory())
  }

  const copy = async (code) => setMessage((await copyText(shareUrl(code))) ? 'Link copied.' : 'Copy failed.')

  return (
    <div className="card">
      <div className="row between">
        <h1>My uploads</h1>
        {items.length > 0 && (
          <button
            type="button"
            className="secondary small"
            onClick={() => {
              if (window.confirm('Clear the list? Files stay on the server until they expire.')) {
                clearHistory()
                setItems([])
              }
            }}
          >
            Clear list
          </button>
        )}
      </div>
      <p className="muted small">Saved only in this browser.</p>
      {message && <p className="info">{message}</p>}
      {items.length === 0 ? (
        <p className="muted">
          No uploads yet. <Link to="/">Upload a file</Link>
        </p>
      ) : (
        <ul className="history">
          {items.map((item) => {
            const expired = isPast(item.expiresAt)
            return (
              <li key={item.code} className={expired ? 'expired' : ''}>
                <span className="icon">{fileIcon(item.mimeType)}</span>
                <div className="grow">
                  <Link to={`/f/${item.code}`} className="break">
                    {item.originalFilename}
                  </Link>
                  <div className="muted small">
                    {formatBytes(item.sizeBytes)} · {formatDate(item.createdAt)} · {timeLeft(item.expiresAt)}
                    {item.hasPassword ? ' · 🔒' : ''}
                  </div>
                </div>
                <button
                  type="button"
                  className="secondary small"
                  onClick={() => copy(item.code)}
                  disabled={expired}
                >
                  Copy link
                </button>
                <button type="button" className="danger small" onClick={() => remove(item)}>
                  Delete
                </button>
              </li>
            )
          })}
        </ul>
      )}
    </div>
  )
}
