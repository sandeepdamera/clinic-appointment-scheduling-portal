import { NavLink, Outlet } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';

export function Layout() {
  const { user, logout } = useAuth();

  return (
    <>
      <header className="topbar">
        <span className="brand">Clinic Scheduling</span>
        <nav>
          {user?.role === 'Patient' && (
            <>
              <NavLink to="/book">Find a time</NavLink>
              <NavLink to="/appointments">My appointments</NavLink>
            </>
          )}
          {user?.role === 'Staff' && (
            <>
              <NavLink to="/staff/slots">Publish slots</NavLink>
              <NavLink to="/staff/appointments">All appointments</NavLink>
            </>
          )}
        </nav>
        {user ? (
          <span className="who">
            {user.fullName} <span className="badge">{user.role}</span>
            <button className="link" onClick={logout}>
              Sign out
            </button>
          </span>
        ) : (
          <span className="who">
            <NavLink to="/login">Sign in</NavLink>
            <NavLink to="/register">Register</NavLink>
          </span>
        )}
      </header>
      <main className="container">
        <Outlet />
      </main>
    </>
  );
}
