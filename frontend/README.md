# Frontend (React + Vite)

Single-page app for the AMD201 file sharing service. Owner: Member 2.

## Pages

| Route      | Page       | What it does                                                                                                                                                                                                                                                     |
| ---------- | ---------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `/`        | Upload     | Drag & drop or pick a file (max 10 MB), choose expiry (1 hour / 1 day / 7 days / never), download limit and optional password. Shows a live **upload progress bar** and copies the short link to the clipboard automatically.                                    |
| `/f/:code` | File       | Shows file info (name, size, type, expiry, downloads used). Images (JPEG, PNG, GIF, WebP) are previewed inline, other files get a Download button. Password-protected files show a **password prompt** first. Expired or used-up links show a clear 410 message. |
| `/history` | My uploads | List of files uploaded from this browser (saved in `localStorage`), with copy link and delete.                                                                                                                                                                   |

## Run locally

Requirements: Node 22+.

```bash
cd frontend
npm install
cp .env.example .env.local

# A. With the real backend (run `dotnet run` in backend/FileSharing.Api first, it listens on :5086)
npm run dev            # http://localhost:5173, /files is proxied to the API

# B. Without a backend (fake data in the browser, good for UI work and rehearsing the demo)
npm run dev:mock
```

Other scripts: `npm run lint` (ESLint + Prettier check, also runs in CI), `npm run format`, `npm run build`.

## Configuration

| Variable            | Meaning                                                                                                     |
| ------------------- | ----------------------------------------------------------------------------------------------------------- |
| `VITE_API_URL`      | Base URL of the API in production, e.g. `https://amd201-api.onrender.com`. Empty = same origin / dev proxy. |
| `VITE_PROXY_TARGET` | Where the dev server proxies `/files` (default `http://localhost:5086`).                                    |
| `VITE_USE_MOCK`     | `true` to use the in-browser fake API.                                                                      |

Vite reads these at **build time**, so set `VITE_API_URL` in the build step (Docker build arg or the hosting platform's env vars).

## API used

See `src/api/client.js`. It matches `FilesController`:

| Call                                                                              | Used for                                                                                                                                       |
| --------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------- |
| `POST /files` (multipart: `file`, `expiresInMinutes`, `maxDownloads`, `password`) | upload, with `onUploadProgress`                                                                                                                |
| `GET /files/{code}/info`                                                          | file page metadata (does not count as a download)                                                                                              |
| `GET /files/{code}` / `POST /files/{code}` `{ password }`                         | fetch the bytes once as a Blob; the same Blob is used for the image preview and the Save button, so previewing + saving costs **one** download |
| `DELETE /files/{code}`                                                            | delete from history                                                                                                                            |

Errors are read from the backend's `{ message }` body and mapped by status: 400 rejected file, 401 wrong password, 404 not found, 410 expired or limit reached.

## Structure

```
src/
  api/        client.js (axios, real API), mock.js (fake API), index.js (switch + constants)
  components/ DropZone, ProgressBar, CopyField
  pages/      UploadPage, FilePage, HistoryPage
  history.js  localStorage upload history
  format.js   bytes / dates / clipboard helpers
```
