
// Client for the real backend (backend/FileSharing.Api/Controllers/FilesController.cs).
//
//   POST   /files              multipart: file, expiresInMinutes?, maxDownloads?, password? -> FileResponseDto
//   POST   /files/multiple     multipart: files, expiresInMinutes?, maxDownloads?, password? -> FileResponseDto[]
//   GET    /files/{code}/info  -> 200 FileResponseDto | 404 | 410
//   GET    /files/{code}       -> file bytes (counts 1 download) | 404 | 410
//   POST   /files/{code}       JSON { password } -> file bytes | 401 | 404 | 410
//   DELETE /files/{code}       -> 204 | 404
//
// Errors come back as { message }.

import axios from 'axios'

const http = axios.create({
    baseURL: import.meta.env.VITE_API_URL || '',
})

const path = (code) => `/files/${encodeURIComponent(code)}`

async function readMessage(data) {
    // Download calls use responseType 'blob',
    // so JSON errors arrive as a Blob.
    if (data instanceof Blob) {
        try {
            return JSON.parse(await data.text())
        } catch {
            return null
        }
    }

    return data
}

const FALLBACK = {
    0: 'Cannot reach the server. Check your connection.',
    400: 'The file was rejected.',
    401: 'Wrong password.',
    404: 'File not found.',
    410: 'This file has expired or reached its download limit.',
    413: 'File is larger than 10 MB.',
}

/** Turns an axios error into an Error with .status and a readable message. */
export async function toApiError(err) {
    const status = err.response?.status ?? 0
    const body = await readMessage(err.response?.data)

    const e = new Error(
        body?.message ||
        body?.detail ||
        body?.title ||
        FALLBACK[status] ||
        `Request failed (${status})`,
    )

    e.status = status
    return e
}

async function call(promise) {
    try {
        return await promise
    } catch (err) {
        if (axios.isCancel(err)) throw err
        throw await toApiError(err)
    }
}

export const realApi = {
    /**
     * Upload one file.
     */
    async upload(
        { file, expiresInMinutes, maxDownloads, password },
        onProgress,
        signal,
    ) {
        const form = new FormData()

        form.append('file', file)

        if (expiresInMinutes > 0) {
            form.append('expiresInMinutes', String(expiresInMinutes))
        }

        if (maxDownloads > 0) {
            form.append('maxDownloads', String(maxDownloads))
        }

        if (password) {
            form.append('password', password)
        }

        const res = await call(
            http.post('/files', form, {
                signal,
                onUploadProgress: (e) => {
                    if (e.total) {
                        onProgress(Math.round((e.loaded / e.total) * 100))
                    }
                },
            }),
        )

        return res.data
    },

    /**
     * Upload multiple files.
     */
    async uploadMultiple(
        { files, expiresInMinutes, maxDownloads, password },
        onProgress,
        signal,
    ) {
        const form = new FormData()

        files.forEach((file) => {
            form.append('files', file)
        })

        if (expiresInMinutes > 0) {
            form.append('expiresInMinutes', String(expiresInMinutes))
        }

        if (maxDownloads > 0) {
            form.append('maxDownloads', String(maxDownloads))
        }

        if (password) {
            form.append('password', password)
        }

        const res = await call(
            http.post('/files/multiple', form, {
                signal,
                onUploadProgress: (e) => {
                    if (e.total) {
                        onProgress(Math.round((e.loaded / e.total) * 100))
                    }
                },
            }),
        )

        return res.data
    },

    /** Metadata only. Does not count as a download. */
    async info(code) {
        return (await call(http.get(`${path(code)}/info`))).data
    },

    /**
     * Downloads the file bytes (counts as one download).
     * Sends password with POST when given, otherwise uses GET.
     */
    async download(code, password, onProgress) {
        const config = {
            responseType: 'blob',
            onDownloadProgress: (e) => {
                if (e.total) {
                    onProgress?.(Math.round((e.loaded / e.total) * 100))
                }
            },
        }

        const res = await call(
            password
                ? http.post(path(code), { password }, config)
                : http.get(path(code), config),
        )

        return res.data
    },

    async remove(code) {
        await call(http.delete(path(code)))
    },
}
