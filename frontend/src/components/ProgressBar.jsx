export default function ProgressBar({ percent, label = 'Uploading' }) {
  return (
    <div
      className="progress"
      role="progressbar"
      aria-valuenow={percent}
      aria-valuemin={0}
      aria-valuemax={100}
    >
      <div className="bar" style={{ width: `${percent}%` }} />
      <span>{percent < 100 ? `${label} ${percent}%` : 'Processing…'}</span>
    </div>
  )
}
