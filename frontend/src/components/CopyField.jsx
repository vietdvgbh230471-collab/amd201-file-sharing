import { useState } from 'react'
import { copyText } from '../format.js'

export default function CopyField({ value, initiallyCopied = false }) {
  const [copied, setCopied] = useState(initiallyCopied)
  const copy = async () => {
    if (await copyText(value)) {
      setCopied(true)
      setTimeout(() => setCopied(false), 2000)
    }
  }
  return (
    <div className="copyfield">
      <input readOnly value={value} onFocus={(e) => e.target.select()} />
      <button type="button" onClick={copy}>
        {copied ? '✓ Copied' : 'Copy'}
      </button>
    </div>
  )
}
