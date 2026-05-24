// src/utils/fetchHelpers.ts (or whatever you named it)

// parse JSON safely
export async function safeParseJsonResponse<T = any>(res: Response): Promise<T | null> {
  if (!res) return null;
  if (!res.ok) {
    console.warn('Non-OK response', res.status, res.url);
    return null;
  }
  if (res.status === 204) return null;

  const text = await res.text();
  if (!text) return null;

  const contentType = typeof res.headers?.get === 'function'
    ? (res.headers.get('content-type') || '')
    : '';
  const looksLikeJson = contentType.toLowerCase().includes('application/json');

  try {
    return JSON.parse(text) as T;
  } catch (err) {
    console.warn('Failed to parse JSON from', res.url, 'body:', text, err);
    if (contentType && !looksLikeJson) {
      // Non-JSON endpoints may intentionally return plain text.
      return text as T;
    }
    return null;
  }
}

/**
 * Fetch wrapper that automatically adds Authorization header if JWT exists
 */
export async function fetchJson<T = any>(input: RequestInfo, init?: RequestInit): Promise<T | null> {
  try {
    const token = localStorage.getItem('jwtToken');

    const headers = new Headers(init?.headers || {});
    if (token) headers.set('Authorization', `Bearer ${token}`);
    if (!headers.has('Content-Type')) headers.set('Content-Type', 'application/json');

    const res = await fetch(input, {
      ...init,
      headers,
    });

    return await safeParseJsonResponse<T>(res);
  } catch (err) {
    console.error('Network/fetch error for', input, err);
    return null;
  }
}

/**
 * Optional helper for POST requests with JSON body
 */
export async function postJson<T = any>(url: string, body?: any): Promise<T | null> {
  return fetchJson<T>(url, {
    method: 'POST',
    body: body ? JSON.stringify(body) : undefined,
  });
}

export async function putJson<T = any>(url: string, body?: any): Promise<T | null> {
    return fetchJson<T>(url, {
    method: 'PUT',
    body: body ? JSON.stringify(body) : undefined,
  });
}