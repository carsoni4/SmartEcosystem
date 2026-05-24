import { describe, it, expect, vi, afterEach, beforeEach } from 'vitest';
import { safeParseJsonResponse, fetchJson, postJson, putJson } from '../utils/fetch';

describe('fetch utilities', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  beforeEach(() => {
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
  });

  it('returns parsed JSON for OK response', async () => {
    const res = {
      ok: true,
      status: 200,
      url: 'http://test',
      text: async () => JSON.stringify({ hello: 'world' }),
    } as any;

    const parsed = await safeParseJsonResponse<{ hello: string }>(res as Response);

    expect(parsed).toEqual({ hello: 'world' });
  });

  it('returns null for non-ok response', async () => {
    const res = {
      ok: false,
      status: 500,
      url: 'http://test',
      text: async () => 'internal',
    } as any;

    const parsed = await safeParseJsonResponse(res as Response);

    expect(parsed).toBeNull();
  });

  it('returns null for 204 No Content', async () => {
    const res = {
      ok: true,
      status: 204,
      url: 'http://test',
      text: async () => '',
    } as any;

    const parsed = await safeParseJsonResponse(res as Response);

    expect(parsed).toBeNull();
  });

  it('returns null for invalid JSON body', async () => {
    const res = {
      ok: true,
      status: 200,
      url: 'http://test',
      text: async () => 'not-a-json',
    } as any;

    const parsed = await safeParseJsonResponse(res as Response);

    expect(parsed).toBeNull();
  });

  it('fetchJson returns parsed object when fetch resolves with JSON', async () => {
    const fake = {
      ok: true,
      status: 200,
      url: 'http://test',
      text: async () => JSON.stringify({ a: 1 }),
    } as any;

    vi.stubGlobal('fetch', vi.fn(async () => fake as Response));

    const out = await fetchJson<{ a: number }>('http://test');

    expect(out).toEqual({ a: 1 });
  });

  it('fetchJson returns null when fetch throws', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => {
      throw new Error('network');
    }));

    const out = await fetchJson('http://test');

    expect(out).toBeNull();
  });

  it('fetchJson returns null for non-ok fetch response', async () => {
    const fake = {
      ok: false,
      status: 500,
      url: 'http://test',
      text: async () => 'err',
    } as any;

    vi.stubGlobal('fetch', vi.fn(async () => fake as Response));

    const out = await fetchJson('http://test');

    expect(out).toBeNull();
  });

  it('fetchJson adds Authorization header when token exists', async () => {
    // Set a token in localStorage
    localStorage.setItem('jwtToken', 'test-token-123');

    const fake = {
      ok: true,
      status: 200,
      url: 'http://test',
      text: async () => JSON.stringify({ success: true }),
    } as any;

    const mockFetch = vi.fn(async () => fake as Response);
    vi.stubGlobal('fetch', mockFetch);

    await fetchJson('http://test');

    // Verify fetch was called with Authorization header
    expect(mockFetch).toHaveBeenCalledWith(
      'http://test',
      expect.objectContaining({
        headers: expect.any(Headers),
      })
    );

    const callArgs = mockFetch.mock.calls[0] as unknown as [string, RequestInit];
    const headers = callArgs[1].headers as Headers;
    expect(headers.get('Authorization')).toBe('Bearer test-token-123');
  });

  it('fetchJson returns null for empty text response', async () => {
    const res = {
      ok: true,
      status: 200,
      url: 'http://test',
      text: async () => '',
    } as any;

    const parsed = await safeParseJsonResponse(res as Response);

    expect(parsed).toBeNull();
  });

  it('postJson sends POST request with JSON body', async () => {
    const responseData = { id: 1, name: 'test' };
    const fake = {
      ok: true,
      status: 200,
      url: 'http://test',
      text: async () => JSON.stringify(responseData),
    } as any;

    const mockFetch = vi.fn(async () => fake as Response);
    vi.stubGlobal('fetch', mockFetch);

    const result = await postJson('http://test/api', { name: 'test' });

    // Verify postJson returns the parsed response
    expect(result).toEqual(responseData);

    // Verify fetch was called with POST method and JSON body
    expect(mockFetch).toHaveBeenCalledWith(
      'http://test/api',
      expect.objectContaining({
        method: 'POST',
        body: JSON.stringify({ name: 'test' }),
      })
    );
  });

  it('safeParseJsonResponse returns null for null response', async () => {
    // Test the edge case where response is null
    const result = await safeParseJsonResponse(null as any);

    expect(result).toBeNull();
  });

  it('returns text as-is for non-JSON content type', async () => {
    const res = {
      ok: true,
      status: 200,
      url: 'http://test',
      text: async () => 'plain text response',
      headers: {
        get: vi.fn((key: string) => key === 'content-type' ? 'text/plain' : null),
      },
    } as any;

    const parsed = await safeParseJsonResponse<string>(res as Response);

    expect(parsed).toBe('plain text response');
  });

  it('fetchJson does not add Authorization header when no token exists', async () => {
    const fake = {
      ok: true,
      status: 200,
      url: 'http://test',
      text: async () => JSON.stringify({ success: true }),
    } as any;

    const mockFetch = vi.fn(async () => fake as Response);
    vi.stubGlobal('fetch', mockFetch);

    await fetchJson('http://test');

    const callArgs = mockFetch.mock.calls[0] as unknown as [string, RequestInit];
    const headers = callArgs[1].headers as Headers;
    expect(headers.get('Authorization')).toBeNull();
  });

  it('fetchJson sets Content-Type header', async () => {
    const fake = {
      ok: true,
      status: 200,
      url: 'http://test',
      text: async () => JSON.stringify({ success: true }),
    } as any;

    const mockFetch = vi.fn(async () => fake as Response);
    vi.stubGlobal('fetch', mockFetch);

    await fetchJson('http://test');

    const callArgs = mockFetch.mock.calls[0] as unknown as [string, RequestInit];
    const headers = callArgs[1].headers as Headers;
    expect(headers.get('Content-Type')).toBe('application/json');
  });

  it('safeParseJsonResponse handles response without headers.get method', async () => {
    const res = {
      ok: true,
      status: 200,
      url: 'http://test',
      text: async () => JSON.stringify({ data: 'test' }),
      headers: null, // No headers object
    } as any;

    const parsed = await safeParseJsonResponse(res as Response);

    expect(parsed).toEqual({ data: 'test' });
  });

  it('putJson sends PUT request with JSON body', async () => {
    const responseData = { id: 1, name: 'updated' };
    const fake = {
      ok: true,
      status: 200,
      url: 'http://test',
      text: async () => JSON.stringify(responseData),
    } as any;

    const mockFetch = vi.fn(async () => fake as Response);
    vi.stubGlobal('fetch', mockFetch);

    const result = await putJson('http://test/api/1', { name: 'updated' });

    expect(result).toEqual(responseData);
    expect(mockFetch).toHaveBeenCalledWith(
      'http://test/api/1',
      expect.objectContaining({
        method: 'PUT',
        body: JSON.stringify({ name: 'updated' }),
      })
    );
  });

  it('putJson sends PUT request without body when undefined', async () => {
    const responseData = { success: true };
    const fake = {
      ok: true,
      status: 200,
      url: 'http://test',
      text: async () => JSON.stringify(responseData),
    } as any;

    const mockFetch = vi.fn(async () => fake as Response);
    vi.stubGlobal('fetch', mockFetch);

    const result = await putJson('http://test/api/1');

    expect(result).toEqual(responseData);
    const callArgs = mockFetch.mock.calls[0] as unknown as [string, RequestInit];
    expect(callArgs[1].body).toBeUndefined();
  });
});
