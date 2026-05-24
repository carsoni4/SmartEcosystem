import { beforeEach, describe, expect, it, vi } from 'vitest';

import {
  DEFAULT_LINE_COLORS,
  getLineChartColors,
  resetLineChartColors,
  saveLineChartColors,
} from '../utils/chartColors';

const mockJwtDecode = vi.fn();

vi.mock('jwt-decode', () => ({
  jwtDecode: (...args: unknown[]) => mockJwtDecode(...args),
}));

describe('chartColors user-scoped storage', () => {
  beforeEach(() => {
    localStorage.clear();
    vi.clearAllMocks();
  });

  it('stores and reads colors separately per user identity', () => {
    mockJwtDecode.mockReturnValueOnce({ userId: 'alice' });
    localStorage.setItem('jwtToken', 'token-alice');

    saveLineChartColors({
      ph: '#111111',
      water: '#222222',
      temp: '#333333',
      oxygen: '#444444',
    });

    mockJwtDecode.mockReturnValueOnce({ userId: 'bob' });
    localStorage.setItem('jwtToken', 'token-bob');

    saveLineChartColors({
      ph: '#aaaaaa',
      water: '#bbbbbb',
      temp: '#cccccc',
      oxygen: '#dddddd',
    });

    mockJwtDecode.mockReturnValueOnce({ userId: 'alice' });
    localStorage.setItem('jwtToken', 'token-alice');
    expect(getLineChartColors()).toEqual({
      ph: '#111111',
      water: '#222222',
      temp: '#333333',
      oxygen: '#444444',
    });

    mockJwtDecode.mockReturnValueOnce({ userId: 'bob' });
    localStorage.setItem('jwtToken', 'token-bob');
    expect(getLineChartColors()).toEqual({
      ph: '#aaaaaa',
      water: '#bbbbbb',
      temp: '#cccccc',
      oxygen: '#dddddd',
    });
  });

  it('reset only clears the current user scope', () => {
    mockJwtDecode.mockReturnValueOnce({ userId: 'alice' });
    localStorage.setItem('jwtToken', 'token-alice');
    saveLineChartColors({
      ph: '#111111',
      water: '#222222',
      temp: '#333333',
      oxygen: '#444444',
    });

    mockJwtDecode.mockReturnValueOnce({ userId: 'bob' });
    localStorage.setItem('jwtToken', 'token-bob');
    saveLineChartColors({
      ph: '#aaaaaa',
      water: '#bbbbbb',
      temp: '#cccccc',
      oxygen: '#dddddd',
    });

    mockJwtDecode.mockReturnValueOnce({ userId: 'alice' });
    localStorage.setItem('jwtToken', 'token-alice');
    resetLineChartColors();

    mockJwtDecode.mockReturnValueOnce({ userId: 'alice' });
    localStorage.setItem('jwtToken', 'token-alice');
    expect(getLineChartColors()).toEqual(DEFAULT_LINE_COLORS);

    mockJwtDecode.mockReturnValueOnce({ userId: 'bob' });
    localStorage.setItem('jwtToken', 'token-bob');
    expect(getLineChartColors()).toEqual({
      ph: '#aaaaaa',
      water: '#bbbbbb',
      temp: '#cccccc',
      oxygen: '#dddddd',
    });
  });

  it('falls back to default colors when token cannot be decoded', () => {
    mockJwtDecode.mockImplementationOnce(() => {
      throw new Error('invalid token');
    });

    localStorage.setItem('jwtToken', 'invalid-token');

    expect(getLineChartColors()).toEqual(DEFAULT_LINE_COLORS);
  });

  it('falls back to default colors when stored data is invalid JSON', () => {
    mockJwtDecode.mockReturnValueOnce({ userId: 'alice' });
    localStorage.setItem('jwtToken', 'token-alice');
    localStorage.setItem('lineChartColors:alice', 'not-valid-json{]');

    expect(getLineChartColors()).toEqual(DEFAULT_LINE_COLORS);
  });

  it('uses default colors for invalid hex values in stored data', () => {
    mockJwtDecode.mockReturnValueOnce({ userId: 'alice' });
    localStorage.setItem('jwtToken', 'token-alice');
    saveLineChartColors({
      ph: '#111111',
      water: '#222222',
      temp: '#333333',
      oxygen: '#444444',
    });

    // Now corrupt the data
    const stored = localStorage.getItem('lineChartColors:alice');
    const parsed = JSON.parse(stored!);
    parsed.ph = 'not-a-hex-color'; // Invalid hex
    localStorage.setItem('lineChartColors:alice', JSON.stringify(parsed));

    mockJwtDecode.mockReturnValueOnce({ userId: 'alice' });
    localStorage.setItem('jwtToken', 'token-alice');

    const result = getLineChartColors();
    expect(result.ph).toBe(DEFAULT_LINE_COLORS.ph); // Should use default
    expect(result.water).toBe('#222222'); // Should keep valid color
  });

  it('accepts explicit userScope parameter', () => {
    saveLineChartColors({
      ph: '#abcdef',
      water: '#123456',
      temp: '#fedcba',
      oxygen: '#654321',
    }, 'explicit-user');

    const result = getLineChartColors('explicit-user');
    expect(result).toEqual({
      ph: '#abcdef',
      water: '#123456',
      temp: '#fedcba',
      oxygen: '#654321',
    });
  });

  it('returns default colors when no token and no userScope provided', () => {
    localStorage.clear();
    
    const result = getLineChartColors();
    expect(result).toEqual(DEFAULT_LINE_COLORS);
  });

  it('handles username fallback when userId is not available', () => {
    mockJwtDecode.mockReturnValueOnce({ username: 'john-doe' });
    localStorage.setItem('jwtToken', 'token-john');
    saveLineChartColors({
      ph: '#111111',
      water: '#222222',
      temp: '#333333',
      oxygen: '#444444',
    });

    mockJwtDecode.mockReturnValueOnce({ username: 'john-doe' });
    localStorage.setItem('jwtToken', 'token-john');

    const result = getLineChartColors();
    expect(result).toEqual({
      ph: '#111111',
      water: '#222222',
      temp: '#333333',
      oxygen: '#444444',
    });
  });

  it('handles sub claim fallback when userId and username are not available', () => {
    mockJwtDecode.mockReturnValueOnce({ sub: 'user-uuid-123' });
    localStorage.setItem('jwtToken', 'token-uuid');
    saveLineChartColors({
      ph: '#aabbcc',
      water: '#bbccdd',
      temp: '#ccddee',
      oxygen: '#ddeeee',
    });

    mockJwtDecode.mockReturnValueOnce({ sub: 'user-uuid-123' });
    localStorage.setItem('jwtToken', 'token-uuid');

    const result = getLineChartColors();
    expect(result).toEqual({
      ph: '#aabbcc',
      water: '#bbccdd',
      temp: '#ccddee',
      oxygen: '#ddeeee',
    });
  });

  it('sanitizes userId for storage key', () => {
    mockJwtDecode.mockReturnValueOnce({ userId: 'alice@example.com' });
    localStorage.setItem('jwtToken', 'token');
    saveLineChartColors({
      ph: '#111111',
      water: '#222222',
      temp: '#333333',
      oxygen: '#444444',
    });

    // Verify the key was sanitized
    expect(localStorage.getItem('lineChartColors:alice_example_com')).toBeDefined();
  });

  it('returns anonymous storage when no user identifier found', () => {
    mockJwtDecode.mockReturnValueOnce({ other: 'data' });
    localStorage.setItem('jwtToken', 'token');
    saveLineChartColors({
      ph: '#111111',
      water: '#222222',
      temp: '#333333',
      oxygen: '#444444',
    });

    const stored = localStorage.getItem('lineChartColors:anonymous');
    expect(stored).toBeDefined();
  });

  it('reset function with explicit userScope', () => {
    saveLineChartColors({
      ph: '#111111',
      water: '#222222',
      temp: '#333333',
      oxygen: '#444444',
    }, 'custom-user');

    resetLineChartColors('custom-user');

    const result = getLineChartColors('custom-user');
    expect(result).toEqual(DEFAULT_LINE_COLORS);
  });
});
