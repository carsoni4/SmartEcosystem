import {
  BrowserRouter as Router,
  Routes,
  Route,
  Link,
  Navigate,
  useLocation,
} from 'react-router-dom';
import React, { useEffect, useState } from 'react';
import Home from './home';
import Admin from './admin';
import Login from './login';
import Account from './account';
import History from './history';
import Settings from './settings';
import ChangePassword from './changePassword';
import Signup from './signup';
import ProtectedRoute from './components/protectedRoute';
import './styles/computer.css';
import './styles/mobile.css';
import { isAdminUser, isTokenValid } from './utils/jwt';
import { AUTH_TOKEN_CHANGED_EVENT, AUTH_TOKEN_KEY } from './utils/authToken';
import {
  HomeIcon,
  Cog6ToothIcon,
  ClockIcon,
  AdjustmentsVerticalIcon,
  UserCircleIcon,
} from '@heroicons/react/24/outline';

const NavItem: React.FC<{
  to: string;
  label: string;
  icon?: React.ReactNode;
}> = ({ to, label, icon }) => {
  const location = useLocation();
  const isActive = location.pathname === to || (to === '/' && location.pathname === '/');

  return (
    <li className="sidebar-nav-item-wrapper">
      {isActive && <div className="sidebar-nav-active-indicator" />}

      <Link to={to} className="sidebar-nav-item" title={label}>
        <span className="sidebar-nav-icon">
          {icon ?? <span className="sidebar-nav-icon-placeholder" />}
        </span>
        <span className="sidebar-nav-label">{label}</span>
      </Link>
    </li>
  );
};

const AppLayout: React.FC = () => {
  const [, setAuthSyncTick] = useState(0);
  const loggedIn = isTokenValid();
  const canAccessAdmin = loggedIn && isAdminUser();
  const location = useLocation();
  const [isMobileNavOpen, setIsMobileNavOpen] = useState(false);

  useEffect(() => {
    const syncAuthState = () => {
      setAuthSyncTick((prev) => prev + 1);
    };

    const handleStorage = (event: StorageEvent) => {
      if (event.key === null || event.key === AUTH_TOKEN_KEY) {
        syncAuthState();
      }
    };

    window.addEventListener(AUTH_TOKEN_CHANGED_EVENT, syncAuthState);
    window.addEventListener('storage', handleStorage);

    return () => {
      window.removeEventListener(AUTH_TOKEN_CHANGED_EVENT, syncAuthState);
      window.removeEventListener('storage', handleStorage);
    };
  }, []);

  useEffect(() => {
    setIsMobileNavOpen(false);
  }, [location.pathname]);

  return (
    <div className="app-layout">
      <aside className={`app-sidebar ${isMobileNavOpen ? 'app-sidebar-mobile-open' : ''}`}>
        <div className="app-sidebar-header">
          <div className="app-sidebar-brand">
            <div className="app-logo-box">
              <img src="/fishtankicon.png" alt="Fishtank logo" className="app-logo-image" />
            </div>
            <h1 className="app-logo-title">Fishtank</h1>
          </div>
          <button
            type="button"
            className="app-sidebar-menu-toggle"
            aria-label="Toggle navigation menu"
            aria-expanded={isMobileNavOpen}
            onClick={() => setIsMobileNavOpen((prev) => !prev)}
          >
            {isMobileNavOpen ? 'Close' : 'Menu'}
          </button>
        </div>

        <nav className="app-sidebar-nav">
          <ul className="app-sidebar-nav-top">
            <NavItem
              to="/"
              label="Dashboard"
              icon={<HomeIcon className="sidebar-hero-icon" aria-hidden="true" />}
            />
            <NavItem
              to="/settings"
              label="Settings"
              icon={<Cog6ToothIcon className="sidebar-hero-icon" aria-hidden="true" />}
            />
            <NavItem
              to="/history"
              label="History"
              icon={<ClockIcon className="sidebar-hero-icon" aria-hidden="true" />}
            />
            <NavItem
              to="/account"
              label="Account"
              icon={<UserCircleIcon className="sidebar-hero-icon" aria-hidden="true" />}
            />
          </ul>

          <ul className="app-sidebar-nav-bottom">
            {canAccessAdmin && (
              <NavItem
                to="/admin"
                label="Admin Page"
                icon={<AdjustmentsVerticalIcon className="sidebar-hero-icon" aria-hidden="true" />}
              />
            )}
          </ul>
        </nav>

        <div className="app-sidebar-footer">
          <p className="app-sidebar-footer-text">© 2026 Fishtank Monitor</p>
        </div>
      </aside>

      <div className="app-main-shell">
        <div className="app-main-padding">
          <div className="app-content-container">
            <div className="app-route-content">
              <Routes>
                <Route
                  path="/login"
                  element={loggedIn ? <Navigate to="/" replace /> : <Login />}
                />
                <Route path="/signup" element={<Signup />} />
                <Route
                  path="/"
                  element={
                    <ProtectedRoute>
                      <Home />
                    </ProtectedRoute>
                  }
                />
                <Route
                  path="/home"
                  element={
                    <ProtectedRoute>
                      <Home />
                    </ProtectedRoute>
                  }
                />
                <Route
                  path="/settings"
                  element={
                    <ProtectedRoute>
                      <Settings />
                    </ProtectedRoute>
                  }
                />
                <Route
                  path="/changePassword"
                  element={
                    <ProtectedRoute>
                      <ChangePassword/>
                    </ProtectedRoute>
                  }
                />
                <Route
                  path="/history"
                  element={
                    <ProtectedRoute>
                      <History />
                    </ProtectedRoute>
                  }
                />
                <Route
                  path="/admin"
                  element={
                    <ProtectedRoute requireAdmin>
                      <Admin />
                    </ProtectedRoute>
                  }
                />
                <Route
                  path="/account"
                  element={
                    <ProtectedRoute>
                      <Account />
                    </ProtectedRoute>
                  }
                />
                <Route path="*" element={<Navigate to="/" replace />} />
              </Routes>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
};

function App() {
  return (
    <Router>
      <AppLayout />
    </Router>
  );
}

export default App;