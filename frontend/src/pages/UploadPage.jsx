import { useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import {
    api,
    BLOCKED_EXTENSIONS,
    DOWNLOAD_LIMITS,
    EXPIRY_OPTIONS,
    MAX_FILE_BYTES
} from '../api/index.js'
import CopyField from '../components/CopyField.jsx'
import ProgressBar from '../components/ProgressBar.jsx'
import { copyText, formatBytes, shareUrl, timeLeft } from '../format.js'
import { addToHistory } from '../history.js'

const initialOptions = {
    expiresInMinutes: 1440,
    maxDownloads: 0,
    password: ''
}

function validate(f) {
    if (f.size === 0) return 'This file is empty.'
    if (f.size > MAX_FILE_BYTES) {
        return `File is ${formatBytes(f.size)}. The limit is 10 MB.`
    }
    if (BLOCKED_EXTENSIONS.test(f.name)) {
        return 'Executable and script files are not allowed.'
    }
    return ''
}

export default function UploadPage() {
    const [files, setFiles] = useState([])
    const [options, setOptions] = useState(initialOptions)
    const [progress, setProgress] = useState(null)
    const [error, setError] = useState('')
    const [results, setResults] = useState([])
    const abort = useRef(null)

    // Select multiple files
    const choose = (event) => {
        const selectedFiles = Array.from(event.target.files || [])

        setResults([])
        setError('')

        if (selectedFiles.length > 5) {
            setFiles([])
            setError('You can select a maximum of 5 files.')
            event.target.value = ''
            return
        }

        const invalidFile = selectedFiles.find((file) => validate(file))

        if (invalidFile) {
            setFiles(selectedFiles)
            setError(`${invalidFile.name}: ${validate(invalidFile)}`)
            return
        }

        setFiles(selectedFiles)
    }

    // Upload all selected files
    const upload = async (e) => {
        e.preventDefault()

        if (files.length === 0 || files.some((file) => validate(file))) {
            return
        }

        setError('')
        setResults([])
        setProgress(0)

        abort.current = new AbortController()

        try {
            const uploadedFiles = await api.uploadMultiple(
                { files, ...options },
                setProgress,
                abort.current.signal
            )

            uploadedFiles.forEach((uploaded) => addToHistory(uploaded))

            setResults(uploadedFiles)
            setFiles([])
            setOptions(initialOptions)
        } catch (err) {
            if (err.name !== 'CanceledError' && err.name !== 'AbortError') {
                setError(err.message || 'Upload failed.')
            }
        } finally {
            setProgress(null)
            abort.current = null
        }
    }

    const uploading = progress !== null

    const set = (key, parse = (v) => v) => (e) => {
        setOptions({
            ...options,
            [key]: parse(e.target.value)
        })
    }

    return (
        <div className="stack">
            <form className="card" onSubmit={upload}>
                <h1>Share multiple files</h1>

                <label>
                    Choose files (maximum 5 files, 10 MB each)
                    <input
                        type="file"
                        multiple
                        onChange={choose}
                        disabled={uploading}
                    />
                </label>

                {files.length > 0 && (
                    <div className="stack">
                        <h3>Selected files ({files.length})</h3>

                        {files.map((file, index) => (
                            <div className="row" key={`${file.name}-${index}`}>
                                <span className="grow">
                                    {file.name} · {formatBytes(file.size)}
                                </span>
                                <span className="muted">
                                    {validate(file) ? 'Invalid' : 'Ready'}
                                </span>
                            </div>
                        ))}
                    </div>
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
                        <select
                            value={options.maxDownloads}
                            onChange={set('maxDownloads', Number)}
                            disabled={uploading}
                        >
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

                        <button
                            type="button"
                            className="secondary"
                            onClick={() => abort.current?.abort()}
                        >
                            Cancel
                        </button>
                    </div>
                ) : (
                    <button
                        type="submit"
                        disabled={
                            files.length === 0 ||
                            files.some((file) => Boolean(validate(file)))
                        }
                    >
                        Upload all files
                    </button>
                )}

                {error && <p className="error">{error}</p>}
            </form>

            {results.length > 0 && (
                <div className="card success">
                    <h2>✅ Uploaded {results.length} file(s) successfully!</h2>

                    {results.map((result) => (
                        <div className="stack" key={result.code}>
                            <h3>{result.originalFilename}</h3>

                            <CopyField value={shareUrl(result.code)} />

                            <div className="muted">
                                {formatBytes(result.sizeBytes)} · {timeLeft(result.expiresAt)}
                                {result.maxDownloads
                                    ? ` · max ${result.maxDownloads} download(s)`
                                    : ''}
                                {result.hasPassword ? ' · 🔒 password protected' : ''}
                            </div>

                            <Link className="button" to={`/f/${result.code}`}>
                                Open file page
                            </Link>
                            <hr />
                        </div>
                    ))}

                    <Link className="button secondary" to="/history">
                        My uploads
                    </Link>
                </div>
            )}
        </div>
    )
}