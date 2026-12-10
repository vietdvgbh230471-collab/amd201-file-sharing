import { useRef, useState } from 'react'
import { formatBytes } from '../format.js'

/** Drag-and-drop area that also opens the file picker on click or Enter. */
export default function DropZone({ file, onFile, disabled }) {
  const input = useRef(null)
  const [over, setOver] = useState(false)

  const pick = (files) => {
    if (!disabled && files?.length) onFile(files[0])
  }

  return (
    <div
      className={`dropzone ${over ? 'over' : ''} ${disabled ? 'disabled' : ''}`}
      role="button"
      tabIndex={0}
      aria-label="Choose a file to upload"
      onClick={() => !disabled && input.current.click()}
      onKeyDown={(e) => (e.key === 'Enter' || e.key === ' ') && !disabled && input.current.click()}
      onDragOver={(e) => {
        e.preventDefault()
        setOver(true)
      }}
      onDragLeave={() => setOver(false)}
      onDrop={(e) => {
        e.preventDefault()
        setOver(false)
        pick(e.dataTransfer.files)
      }}
    >
      <input
        ref={input}
        type="file"
        hidden
        onChange={(e) => {
          pick(e.target.files)
          e.target.value = '' // allow choosing the same file again
        }}
      />
      {file ? (
        <>
          <div className="big">📎 {file.name}</div>
          <div className="muted">{formatBytes(file.size)} · click or drop to change</div>
        </>
      ) : (
        <>
          <div className="big">⬆️ Drag & drop a file here</div>
          <div className="muted">or click to choose · max 10 MB</div>
        </>
      )}
    </div>
  )
}
