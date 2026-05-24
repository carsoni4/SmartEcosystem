import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { getTokenPayload, isTokenValid, isAdminUser, type JwtPayload } from '../utils/jwt';

// Mock jwt-decode
vi.mock('jwt-decode', () => ({
  jwtDecode: vi.fn(),
}));

import { jwtDecode } from 'jwt-decode';

describe('JWT utilities', () => {
  beforeEach(() => {
    // Mock localStorage
    const storage: Record<string, string> = {};
    vi.stubGlobal('localStorage', {
      getItem: vi.fn((key: string) => storage[key] ?? null),
      setItem: vi.fn((key: string, value: string) => {
        storage[key] = value;
      }),
      removeItem: vi.fn((key: string) => {
        delete storage[key];
      }),
      clear: vi.fn(() => {
        Object.keys(storage).forEach((k) => delete storage[k]);
      }),
    });

    // Mock Date.now to return a fixed time (1000 seconds)
    vi.spyOn(Date, 'now').mockReturnValue(1000 * 1000); // 1000 seconds in milliseconds
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.clearAllMocks();
  });

  describe('getTokenPayload', () => {
    it('returns decoded payload for valid token', () => {
      // Mock jwtDecode to return a valid payload
      const mockPayload: JwtPayload = {
        exp: 2000,
        userId: 'user123',
        username: 'testuser',
        jti: 'jwt-id-123',
      };
      vi.mocked(jwtDecode).mockReturnValue(mockPayload);

      const result = getTokenPayload('valid-token');

      expect(result).toEqual(mockPayload);
      expect(jwtDecode).toHaveBeenCalledWith('valid-token');
    });

    it('returns null for invalid token', () => {
      // Mock jwtDecode to throw an error
      vi.mocked(jwtDecode).mockImplementation(() => {
        throw new Error('Invalid token');
      });

      const result = getTokenPayload('invalid-token');

      expect(result).toBeNull();
    });
  });

  describe('isTokenValid', () => {
    it('returns true for valid unexpired token', () => {
      // Set up localStorage with a token
      localStorage.setItem('jwtToken', 'valid-token');

      // Mock jwtDecode to return a payload with future expiration
      const mockPayload: JwtPayload = {
        exp: 2000, // expires at 2000 seconds, current time is 1000 seconds
        userId: 'user123',
        username: 'testuser',
        jti: 'jwt-id-123',
      };
      vi.mocked(jwtDecode).mockReturnValue(mockPayload);

      const result = isTokenValid();

      expect(result).toBe(true);
    });

    it('returns false when no token in localStorage', () => {
      // Don't set any token in localStorage
      const result = isTokenValid();

      expect(result).toBe(false);
    });

    it('returns false for expired token', () => {
      // Set up localStorage with a token
      localStorage.setItem('jwtToken', 'expired-token');

      // Mock jwtDecode to return a payload with past expiration
      const mockPayload: JwtPayload = {
        exp: 500, // expired at 500 seconds, current time is 1000 seconds
        userId: 'user123',
        username: 'testuser',
        jti: 'jwt-id-123',
      };
      vi.mocked(jwtDecode).mockReturnValue(mockPayload);

      const result = isTokenValid();

      expect(result).toBe(false);
    });

    it('returns false when token cannot be decoded', () => {
      // Set up localStorage with an invalid token
      localStorage.setItem('jwtToken', 'invalid-token');

      // Mock jwtDecode to throw an error
      vi.mocked(jwtDecode).mockImplementation(() => {
        throw new Error('Invalid token');
      });

      const result = isTokenValid();

      expect(result).toBe(false);
    });

    it('returns false when payload has no expiration', () => {
      // Set up localStorage with a token
      localStorage.setItem('jwtToken', 'no-exp-token');

      // Mock jwtDecode to return a payload without exp
      const mockPayload = {
        userId: 'user123',
        username: 'testuser',
        jti: 'jwt-id-123',
      } as any;
      vi.mocked(jwtDecode).mockReturnValue(mockPayload);

      const result = isTokenValid();

      expect(result).toBe(false);
    });
  });

  describe('isAdminUser', () => {
    it('returns false when no token in localStorage', () => {
      const result = isAdminUser();
      expect(result).toBe(false);
    });

    it('returns true when username is admin', () => {
      localStorage.setItem('jwtToken', 'valid-token');
      const mockPayload: JwtPayload = {
        exp: 2000,
        userId: 'user123',
        username: 'admin',
        jti: 'jwt-id-123',
      };
      vi.mocked(jwtDecode).mockReturnValue(mockPayload);

      const result = isAdminUser();
      expect(result).toBe(true);
    });

    it('returns true when username is admin with mixed case', () => {
      localStorage.setItem('jwtToken', 'valid-token');
      const mockPayload: JwtPayload = {
        exp: 2000,
        userId: 'user123',
        username: 'AdMiN',
        jti: 'jwt-id-123',
      };
      vi.mocked(jwtDecode).mockReturnValue(mockPayload);

      const result = isAdminUser();
      expect(result).toBe(true);
    });

    it('returns true when username is admin with whitespace', () => {
      localStorage.setItem('jwtToken', 'valid-token');
      const mockPayload: JwtPayload = {
        exp: 2000,
        userId: 'user123',
        username: '  admin  ',
        jti: 'jwt-id-123',
      };
      vi.mocked(jwtDecode).mockReturnValue(mockPayload);

      const result = isAdminUser();
      expect(result).toBe(true);
    });

    it('returns true when role is admin string', () => {
      localStorage.setItem('jwtToken', 'valid-token');
      const mockPayload: JwtPayload = {
        exp: 2000,
        userId: 'user123',
        username: 'regularuser',
        jti: 'jwt-id-123',
        role: 'admin',
      };
      vi.mocked(jwtDecode).mockReturnValue(mockPayload);

      const result = isAdminUser();
      expect(result).toBe(true);
    });

    it('returns true when roles array contains admin', () => {
      localStorage.setItem('jwtToken', 'valid-token');
      const mockPayload: JwtPayload = {
        exp: 2000,
        userId: 'user123',
        username: 'regularuser',
        jti: 'jwt-id-123',
        roles: ['user', 'admin', 'moderator'],
      };
      vi.mocked(jwtDecode).mockReturnValue(mockPayload);

      const result = isAdminUser();
      expect(result).toBe(true);
    });

    it('returns true when isAdmin flag is true', () => {
      localStorage.setItem('jwtToken', 'valid-token');
      const mockPayload: JwtPayload = {
        exp: 2000,
        userId: 'user123',
        username: 'regularuser',
        jti: 'jwt-id-123',
        isAdmin: true,
      };
      vi.mocked(jwtDecode).mockReturnValue(mockPayload);

      const result = isAdminUser();
      expect(result).toBe(true);
    });

    it('returns true when microsoft claims role contains admin', () => {
      localStorage.setItem('jwtToken', 'valid-token');
      const mockPayload = {
        exp: 2000,
        userId: 'user123',
        username: 'regularuser',
        jti: 'jwt-id-123',
        'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': 'admin',
      } as any;
      vi.mocked(jwtDecode).mockReturnValue(mockPayload);

      const result = isAdminUser();
      expect(result).toBe(true);
    });

    it('returns true when microsoft claims roles array contains admin', () => {
      localStorage.setItem('jwtToken', 'valid-token');
      const mockPayload = {
        exp: 2000,
        userId: 'user123',
        username: 'regularuser',
        jti: 'jwt-id-123',
        'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': ['user', 'admin'],
      } as any;
      vi.mocked(jwtDecode).mockReturnValue(mockPayload);

      const result = isAdminUser();
      expect(result).toBe(true);
    });

    it('returns false when user has no admin role or flag', () => {
      localStorage.setItem('jwtToken', 'valid-token');
      const mockPayload: JwtPayload = {
        exp: 2000,
        userId: 'user123',
        username: 'regularuser',
        jti: 'jwt-id-123',
        role: 'user',
        roles: ['user'],
        isAdmin: false,
      };
      vi.mocked(jwtDecode).mockReturnValue(mockPayload);

      const result = isAdminUser();
      expect(result).toBe(false);
    });

    it('returns false when token cannot be decoded', () => {
      localStorage.setItem('jwtToken', 'invalid-token');
      vi.mocked(jwtDecode).mockImplementation(() => {
        throw new Error('Invalid token');
      });

      const result = isAdminUser();
      expect(result).toBe(false);
    });
  });
});
