import { useRef, useState } from 'react'

/** Drag-and-drop area that also opens the file picker on click or Enter. Accepts many files at once. */
export default function DropZone({ count, onFiles, disabled }) {
  const input = useRef(null)
  const [over, setOver] = useState(false)

  const pick = (files) => {
    if (!disabled && files?.length) onFiles(Array.from(files))
  }

  return (
    <div
      className={`dropzone ${over ? 'over' : ''} ${disabled ? 'disabled' : ''}`}
      role="button"
      tabIndex={0}
      aria-label="Choose files to upload"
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
        multiple
        hidden
        onChange={(e) => {
          pick(e.target.files)
          e.target.value = '' // allow choosing the same file again
        }}
      />
      {count > 0 ? (
        <>
          <div className="big">📎 {count} file(s) selected</div>
          <div className="muted">click or drop to add more</div>
        </>
      ) : (
        <>
          <div className="big">⬆️ Drag & drop files here</div>
          <div className="muted">or click to choose · several files at once · max 10 MB each</div>
        </>
      )}
    </div>
  )
}
