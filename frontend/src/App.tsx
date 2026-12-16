import { Navigate, Route, Routes } from 'react-router-dom';
import { useAuth } from './auth/AuthContext';
import { Layout } from './components/Layout';
import { RequireRole } from './components/RequireRole';
import { FindAppointmentPage } from './pages/FindAppointmentPage';
import { LoginPage } from './pages/LoginPage';
import { MyAppointmentsPage } from './pages/MyAppointmentsPage';
import { RegisterPage } from './pages/RegisterPage';
import { StaffAppointmentsPage } from './pages/StaffAppointmentsPage';
import { StaffSlotsPage } from './pages/StaffSlotsPage';

function Home() {
  const { user, loading } = useAuth();
  if (loading) return null;
  if (!user) return <Navigate to="/login" replace />;
  return <Navigate to={user.role === 'Staff' ? '/staff/slots' : '/book'} replace />;
}

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<Home />} />
        <Route path="login" element={<LoginPage />} />
        <Route path="register" element={<RegisterPage />} />
        <Route path="book" element={<RequireRole role="Patient"><FindAppointmentPage /></RequireRole>} />
        <Route path="appointments" element={<RequireRole role="Patient"><MyAppointmentsPage /></RequireRole>} />
        <Route path="staff/slots" element={<RequireRole role="Staff"><StaffSlotsPage /></RequireRole>} />
        <Route path="staff/appointments" element={<RequireRole role="Staff"><StaffAppointmentsPage /></RequireRole>} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Route>
    </Routes>
  );
}
