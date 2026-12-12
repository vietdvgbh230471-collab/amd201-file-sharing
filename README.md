# AMD201 — File & Image Sharing Service

A full-stack, cloud-deployed file and image sharing platform built with **.NET 10 Web API**, **React (Vite)**, and **Neon Serverless PostgreSQL**, automated via **Docker** and **GitHub Actions CI/CD** on **Render**.

---

## Live Deployment

* **Frontend Web App (Static Site):** https://amd201-file-sharing-ui.onrender.com
* **Backend REST API (Docker Web Service):** https://amd201-file-sharing.onrender.com
* **Source Repository:** https://github.com/vietdvgbh230471-collab/amd201-file-sharing

> **Note:** Both services run on Render's Free Tier. If the backend container has spun down after 15 minutes of inactivity, the first request may take ~40–50 seconds for cold-start initialization.

---

## System Architecture & Tech Stack

| Layer | Technology | Purpose |
| :--- | :--- | :--- |
| **Frontend** | React, Vite, Axios | Responsive upload/download UI, real-time progress bars, image preview, and local upload history |
| **Backend** | .NET 10 (ASP.NET Core Web API) | RESTful file management, validation, concurrency control, and background cleanup |
| **Database** | PostgreSQL (Neon Cloud) + EF Core | Persistent storage for file metadata, expiry rules, download counters, and password hashes |
| **Security** | BCrypt.Net, FileValidator, CORS | Password-protected shares, dangerous file extension blocking, and exposed `Content-Disposition` headers |
| **DevOps & CI/CD** | Docker, GitHub Actions, Render | Automated unit testing (`xUnit`), container verification, and webhook-triggered continuous deployment |

---

## Key Engineering Features

* **Short Shareable Codes:** Generates collision-checked 6-character alphanumeric codes (excluding ambiguous characters like `0/O` and `1/I`).
* **Access & Lifecycle Controls:** Supports optional **BCrypt password protection**, **maximum download limits** (`1` to `50` downloads), and **time-based expiration** (`1 hour`, `1 day`, `7 days`, or `Never`).
* **Thread-Safe Download Limiting:** Uses per-file `SemaphoreSlim` locks in `FilesController` to prevent race conditions when concurrent users download a file near its limit.
* **Automated Background Cleanup:** Runs an `IHostedService` (`FileCleanupService`) worker to purge expired records and physical files automatically.
* **Strict File Validation:** Enforces a **10 MB** file size cap and blocks executable/script extensions (`.exe`, `.bat`, `.cmd`, `.sh`, `.msi`, `.vbs`, `.ps1`, `.scr`, `.com`, `.pif`, `.dll`).
* **SPA Routing Support:** Configured with Render Rewrite rules (`/* -> /index.html`) so direct share links and page refreshes never return `404`.

---

## REST API Reference

| Method | Endpoint | Description | Request / Payload |
| :--- | :--- | :--- | :--- |
| `POST` | `/files` | Upload a new file | `multipart/form-data`: `file` (required), `expiresInMinutes`, `maxDownloads`, `password` |
| `GET` | `/files/{code}/info` | Retrieve file metadata without incrementing downloads | Path param: `code` (6-char code) |
| `GET` | `/files/{code}` | Download an unprotected file | Path param: `code` (returns binary stream + `Content-Disposition`) |
| `POST` | `/files/{code}` | Download a password-protected file | Path param: `code`, JSON body: `{"password": "..."}` |
| `DELETE` | `/files/{code}` | Manually delete a file and its metadata | Path param: `code` (returns `204 No Content`) |

---

## CI/CD Pipeline (GitHub Actions)

Every push or pull request targeting `main` triggers `.github/workflows/ci-cd.yml`:
1. **Build & Test:** Restores dependencies, compiles the .NET 10 solution, and runs automated `xUnit` integration/unit tests (`FileSharing.Tests`).
2. **Docker Verification:** Builds the multi-stage backend `Dockerfile` to guarantee container readiness.
3. **Continuous Deployment:** Triggers the Render Deploy Hook on successful `main` builds to roll out updates automatically.

---

## Local Development Setup

### Prerequisites
* .NET 10 SDK
* Node.js 20+
* PostgreSQL instance (or Neon connection string)

### 1. Run Backend & Unit Tests
```bash
cd backend
dotnet test
dotnet run --project FileSharing.Api
```
Configure `ConnectionStrings:DefaultConnection` in `appsettings.Development.json` or via user secrets.

### 2. Run Frontend
```bash
cd frontend
npm install
npm run dev
```
By default, set `VITE_API_URL=http://localhost:5000` (or point to the Render API) in `frontend/.env`. Set `VITE_USE_MOCK=true` to test the UI offline with mock data.