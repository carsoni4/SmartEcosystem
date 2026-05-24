import { Navigate } from 'react-router-dom';
import { isAdminUser, isTokenValid } from '../utils/jwt';

interface ProtectedRouteProps {
  children: React.ReactNode; // better than JSX.Element
  requireAdmin?: boolean;
  unauthorizedRedirect?: string;
}

const ProtectedRoute = ({
  children,
  requireAdmin = false,
  unauthorizedRedirect = '/',
}: ProtectedRouteProps) => {
  if (!isTokenValid()) {
    return <Navigate to="/login" replace />;
  }

  if (requireAdmin && !isAdminUser()) {
    return <Navigate to={unauthorizedRedirect} replace />;
  }

  return <>{children}</>;
};

export default ProtectedRoute;
