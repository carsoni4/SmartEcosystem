import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  AUTH_TOKEN_CHANGED_EVENT,
  AUTH_TOKEN_KEY,
  clearAuthToken,
  getAuthToken,
  setAuthToken,
} from '../utils/authToken';

describe('authToken utilities', () => {
  beforeEach(() => {
    localStorage.clear();
    vi.restoreAllMocks();
  });

  it('setAuthToken stores token and dispatches auth change event', () => {
    const listener = vi.fn();
    window.addEventListener(AUTH_TOKEN_CHANGED_EVENT, listener);

    setAuthToken('token-123');

    expect(localStorage.getItem(AUTH_TOKEN_KEY)).toBe('token-123');
    expect(listener).toHaveBeenCalledTimes(1);

    window.removeEventListener(AUTH_TOKEN_CHANGED_EVENT, listener);
  });

  it('clearAuthToken removes token and dispatches auth change event', () => {
    localStorage.setItem(AUTH_TOKEN_KEY, 'token-abc');
    const listener = vi.fn();
    window.addEventListener(AUTH_TOKEN_CHANGED_EVENT, listener);

    clearAuthToken();

    expect(localStorage.getItem(AUTH_TOKEN_KEY)).toBeNull();
    expect(listener).toHaveBeenCalledTimes(1);

    window.removeEventListener(AUTH_TOKEN_CHANGED_EVENT, listener);
  });

  it('setAuthToken trims whitespace and stores normalized value', () => {
    setAuthToken('  token-trimmed  ');

    expect(localStorage.getItem(AUTH_TOKEN_KEY)).toBe('token-trimmed');
    expect(getAuthToken()).toBe('token-trimmed');
  });

  it('setAuthToken with empty value clears stored token', () => {
    localStorage.setItem(AUTH_TOKEN_KEY, 'token-existing');

    setAuthToken('   ');

    expect(localStorage.getItem(AUTH_TOKEN_KEY)).toBeNull();
    expect(getAuthToken()).toBeNull();
  });

  it('getAuthToken returns null when no token is stored', () => {
    const token = getAuthToken();
    expect(token).toBeNull();
  });

  it('getAuthToken returns the stored token', () => {
    setAuthToken('my-token-123');
    const token = getAuthToken();
    expect(token).toBe('my-token-123');
  });

  it('getAuthToken returns token with original whitespace from localStorage', () => {
    // Direct localStorage set (not through setAuthToken)
    // getAuthToken only checks if trimmed version exists but returns original
    localStorage.setItem(AUTH_TOKEN_KEY, '  token-with-spaces  ');
    const token = getAuthToken();
    // The implementation returns the original token, not trimmed
    expect(token).toBe('  token-with-spaces  ');
  });

  it('getAuthToken returns null for empty/whitespace-only tokens', () => {
    localStorage.setItem(AUTH_TOKEN_KEY, '   ');
    const token = getAuthToken();
    expect(token).toBeNull();
  });

  it('setAuthToken dispatches event even when localStorage throws', () => {
    const listener = vi.fn();
    window.addEventListener(AUTH_TOKEN_CHANGED_EVENT, listener);
    
    vi.spyOn(window.localStorage, 'setItem').mockImplementationOnce(() => {
      throw new Error('Storage error');
    });

    expect(() => setAuthToken('token')).not.toThrow();
    expect(listener).toHaveBeenCalledTimes(1);

    window.removeEventListener(AUTH_TOKEN_CHANGED_EVENT, listener);
  });

  it('clearAuthToken dispatches event even when localStorage throws', () => {
    const listener = vi.fn();
    window.addEventListener(AUTH_TOKEN_CHANGED_EVENT, listener);
    
    vi.spyOn(window.localStorage, 'removeItem').mockImplementationOnce(() => {
      throw new Error('Storage error');
    });

    expect(() => clearAuthToken()).not.toThrow();
    expect(listener).toHaveBeenCalledTimes(1);

    window.removeEventListener(AUTH_TOKEN_CHANGED_EVENT, listener);
  });

  it('getAuthToken handles localStorage errors gracefully', () => {
    vi.spyOn(window.localStorage, 'getItem').mockImplementationOnce(() => {
      throw new Error('Storage error');
    });

    const token = getAuthToken();
    expect(token).toBeNull();
  });

  it('returns null when window is undefined', () => {
    const originalWindow = globalThis.window;
    // @ts-ignore
    delete globalThis.window;

    try {
      expect(getAuthToken()).toBeNull();
      expect(setAuthToken).not.toThrow();
      expect(clearAuthToken).not.toThrow();
    } finally {
      globalThis.window = originalWindow;
    }
  });
});
