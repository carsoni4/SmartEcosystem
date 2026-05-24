export const AUTH_TOKEN_KEY = 'jwtToken';
export const AUTH_TOKEN_CHANGED_EVENT = 'auth-token-changed';

const canUseWindow = (): boolean => typeof window !== 'undefined';

const dispatchAuthTokenChanged = (): void => {
  if (!canUseWindow()) {
    return;
  }

  window.dispatchEvent(new Event(AUTH_TOKEN_CHANGED_EVENT));
};

export const getAuthToken = (): string | null => {
  if (!canUseWindow()) {
    return null;
  }

  try {
    const token = window.localStorage.getItem(AUTH_TOKEN_KEY);
    return token && token.trim() ? token : null;
  } catch {
    return null;
  }
};

export const setAuthToken = (token: string): void => {
  if (!canUseWindow()) {
    return;
  }

  const normalizedToken = token.trim();

  try {
    if (normalizedToken) {
      window.localStorage.setItem(AUTH_TOKEN_KEY, normalizedToken);
    } else {
      window.localStorage.removeItem(AUTH_TOKEN_KEY);
    }
  } finally {
    dispatchAuthTokenChanged();
  }
};

export const clearAuthToken = (): void => {
  if (!canUseWindow()) {
    return;
  }

  try {
    window.localStorage.removeItem(AUTH_TOKEN_KEY);
  } finally {
    dispatchAuthTokenChanged();
  }
};
