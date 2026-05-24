import * as jwtService from 'jwt-decode';
import { getAuthToken } from './authToken';

export interface JwtPayload {
  exp: number;     // expiration time in seconds
  userId: string;  // your custom claim
  username: string;
  jti: string;     // JWT ID
  role?: string;
  roles?: string[];
  isAdmin?: boolean;
}

export const getTokenPayload = (token: string): JwtPayload | null => {
  try {
    return jwtService.jwtDecode<JwtPayload>(token);
  } catch {
    return null;
  }
};

export const isTokenValid = (): boolean => {
  const token = getAuthToken();
  if (!token) return false;

  const payload = getTokenPayload(token);
  if (!payload || !payload.exp) return false;

  const now = Date.now() / 1000; // current time in seconds
  return payload.exp > now;
};

const includesAdminRole = (value: unknown): boolean => {
  if (typeof value === 'string') {
    return value.toLowerCase() === 'admin';
  }

  if (Array.isArray(value)) {
    return value.some((entry) => typeof entry === 'string' && entry.toLowerCase() === 'admin');
  }

  return false;
};

export const isAdminUser = (): boolean => {
  const token = getAuthToken();
  if (!token) return false;

  const payload = getTokenPayload(token);
  if (!payload) return false;

  const claims = payload as unknown as Record<string, unknown>;
  const usernameIsAdmin = payload.username?.trim().toLowerCase() === 'admin';
  const hasAdminRole =
    includesAdminRole(payload.role) ||
    includesAdminRole(payload.roles) ||
    includesAdminRole(claims['http://schemas.microsoft.com/ws/2008/06/identity/claims/role']);
  const hasAdminFlag = payload.isAdmin === true;

  return usernameIsAdmin || hasAdminRole || hasAdminFlag;
};
