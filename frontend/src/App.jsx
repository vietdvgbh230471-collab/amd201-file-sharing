import { Link, NavLink, Route, Routes } from 'react-router-dom'
import { USE_MOCK } from './api/index.js'
import UploadPage from './pages/UploadPage.jsx'
import FilePage from './pages/FilePage.jsx'
import HistoryPage from './pages/HistoryPage.jsx'

export default function App() {
  return (
    <>
      <header className="topbar">
        <Link to="/" className="brand">
          ☁️ AMD201 File Sharing
        </Link>
        <nav>
          <NavLink to="/" end>
            Upload
          </NavLink>
          <NavLink to="/history">My uploads</NavLink>
        </nav>
        {USE_MOCK && <span className="badge warn">Mock data</span>}
      </header>
      <main>
        <Routes>
          <Route path="/" element={<UploadPage />} />
          <Route path="/f/:code" element={<FilePage />} />
          <Route path="/history" element={<HistoryPage />} />
          <Route
            path="*"
            element={
              <div className="card">
                <h1>Page not found</h1>
                <Link to="/">Go to upload</Link>
              </div>
            }
          />
        </Routes>
      </main>
    </>
  )
}
