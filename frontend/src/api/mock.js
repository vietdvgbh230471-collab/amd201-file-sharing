
// Fake backend that runs in the browser (npm run dev:mock).
// Same shapes and status codes as FilesController.
// Data is lost on reload.

const files = new Map()

const wait = (ms) => new Promise((r) => setTimeout(r, ms))

const MAX_BYTES = 10 * 1024 * 1024

const BLOCKED =
    /\.(exe|bat|cmd|sh|msi|vbs|ps1|scr|com|pif|dll)$/i

function fail(status, message) {
    return Object.assign(new Error(message), { status })
}

function randomCode() {
    const abc = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'

    return Array.from(
        crypto.getRandomValues(new Uint8Array(6)),
        (b) => abc[b % abc.length],
    ).join('')
}

const toDto = (f) => ({
    code: f.code,
    originalFilename: f.originalFilename,
    mimeType: f.mimeType,
    sizeBytes: f.sizeBytes,
    createdAt: f.createdAt,
    expiresAt: f.expiresAt,
    maxDownloads: f.maxDownloads,
    downloadCount: f.downloadCount,
    hasPassword: Boolean(f.password),
})

function getLive(code) {
    const f = files.get(code.toUpperCase())

    if (!f) {
        throw fail(404, 'Không tìm thấy file.')
    }

    const expired =
        f.expiresAt && new Date(f.expiresAt) <= new Date()

    if (
        expired ||
        (f.maxDownloads && f.downloadCount >= f.maxDownloads)
    ) {
        throw fail(
            410,
            'File đã hết hạn hoặc đã đạt giới hạn lượt tải.',
        )
    }

    return f
}

export const mockApi = {
    // Upload one file - existing function.
    async upload(
        { file, expiresInMinutes, maxDownloads, password },
        onProgress,
        signal,
    ) {
        if (!file || file.size === 0) {
            throw fail(400, 'Vui lòng chọn file hợp lệ để tải lên.')
        }

        if (file.size > MAX_BYTES) {
            throw fail(
                400,
                'Dung lượng file vượt quá giới hạn cho phép (tối đa 10MB).',
            )
        }

        if (BLOCKED.test(file.name)) {
            throw fail(
                400,
                'Định dạng file không được phép tải lên vì lý do bảo mật.',
            )
        }

        for (let p = 0; p <= 100; p += 10) {
            if (signal?.aborted) {
                throw Object.assign(new Error('canceled'), {
                    name: 'CanceledError',
                })
            }

            onProgress(p)
            await wait(100)
        }

        const now = Date.now()

        const f = {
            code: randomCode(),
            originalFilename: file.name,
            mimeType: file.type || 'application/octet-stream',
            sizeBytes: file.size,
            blob: file,
            password: password || null,
            downloadCount: 0,
            maxDownloads:
                maxDownloads > 0 ? maxDownloads : null,
            createdAt: new Date(now).toISOString(),
            expiresAt:
                expiresInMinutes > 0
                    ? new Date(now + expiresInMinutes * 60e3).toISOString()
                    : null,
        }

        files.set(f.code, f)

        return toDto(f)
    },

    // Upload multiple files - new function.
    async uploadMultiple(
        {
            files: selectedFiles,
            expiresInMinutes,
            maxDownloads,
            password,
        },
        onProgress,
        signal,
    ) {
        if (!selectedFiles || selectedFiles.length === 0) {
            throw fail(400, 'Vui lòng chọn ít nhất một file.')
        }

        if (selectedFiles.length > 5) {
            throw fail(400, 'Bạn chỉ được tải lên tối đa 5 file.')
        }

        // Validate all files before uploading.
        for (const file of selectedFiles) {
            if (!file || file.size === 0) {
                throw fail(400, 'Vui lòng chọn file hợp lệ.')
            }

            if (file.size > MAX_BYTES) {
                throw fail(
                    400,
                    `${file.name}: File vượt quá giới hạn 10MB.`,
                )
            }

            if (BLOCKED.test(file.name)) {
                throw fail(
                    400,
                    `${file.name}: Định dạng file không được phép.`,
                )
            }
        }

        const results = []

        // Upload files one by one.
        for (const file of selectedFiles) {
            if (signal?.aborted) {
                throw Object.assign(new Error('canceled'), {
                    name: 'CanceledError',
                })
            }

            const uploaded = await mockApi.upload(
                {
                    file,
                    expiresInMinutes,
                    maxDownloads,
                    password,
                },
                (percent) => {
                    const overallProgress =
                        ((results.length + percent / 100) /
                            selectedFiles.length) *
                        100

                    onProgress(Math.round(overallProgress))
                },
                signal,
            )

            results.push(uploaded)
        }

        return results
    },

    async info(code) {
        await wait(150)
        return toDto(getLive(code))
    },

    async download(code, password, onProgress) {
        const f = getLive(code)

        if (f.password && password !== f.password) {
            throw fail(
                401,
                'File được bảo vệ bằng mật khẩu. Vui lòng nhập đúng mật khẩu.',
            )
        }

        for (let p = 0; p <= 100; p += 25) {
            onProgress?.(p)
            await wait(80)
        }

        f.downloadCount++

        return f.blob
    },

    async remove(code) {
        await wait(100)

        if (!files.delete(code.toUpperCase())) {
            throw fail(404, 'Không tìm thấy file để xóa.')
        }
    },
}
