import { NavLink, Route, Routes } from 'react-router-dom';
import DashboardPage from './pages/Dashboard';
import TrackerPage from './pages/Tracker';
import ProjectsPage from './pages/Projects';
import ProjectDetailPage from './pages/ProjectDetail';
import ActionItemsPage from './pages/ActionItems';
import FollowUpPage from './pages/FollowUp';
import MastersPage from './pages/Masters';
import ImportExportPage from './pages/ImportExport';

const NAV = [
  { to: '/', label: 'Dashboard', end: true },
  { to: '/tracker', label: 'Monthly tracker' },
  { to: '/projects', label: 'Projects' },
  { to: '/actions', label: 'Action items' },
  { to: '/follow-up', label: 'Manager follow-up' },
  { to: '/masters', label: 'People & clients' },
  { to: '/excel', label: 'Import & export' },
];

export default function App() {
  return (
    <div className="shell">
      <aside className="sidebar">
        <div className="brand">
          <span className="brand-mark" aria-hidden>F</span>
          <span className="brand-name">Financials<br />Tracker</span>
        </div>
        <nav aria-label="Main">
          {NAV.map((n) => (
            <NavLink key={n.to} to={n.to} end={n.end} className={({ isActive }) => `nav-link ${isActive ? 'is-active' : ''}`}>
              {n.label}
            </NavLink>
          ))}
        </nav>
      </aside>
      <main className="main">
        <Routes>
          <Route path="/" element={<DashboardPage />} />
          <Route path="/tracker" element={<TrackerPage />} />
          <Route path="/projects" element={<ProjectsPage />} />
          <Route path="/projects/:id" element={<ProjectDetailPage />} />
          <Route path="/actions" element={<ActionItemsPage />} />
          <Route path="/follow-up" element={<FollowUpPage />} />
          <Route path="/masters" element={<MastersPage />} />
          <Route path="/excel" element={<ImportExportPage />} />
          <Route path="*" element={<p>Page not found.</p>} />
        </Routes>
      </main>
    </div>
  );
}
