export type ChartLineColorKey = 'ph' | 'water' | 'temp' | 'oxygen';

export type ChartLineColors = Record<ChartLineColorKey, string>;

import { getTokenPayload } from './jwt';

const STORAGE_KEY_PREFIX = 'lineChartColors';

export const DEFAULT_LINE_COLORS: ChartLineColors = {
  ph: '#8884d8',
  water: '#82ca9d',
  temp: '#ffc658',
  oxygen: '#ff7300',
};

const isHexColor = (value: unknown): value is string => (
  typeof value === 'string' && /^#[0-9a-fA-F]{6}$/.test(value)
);

const toStorageSafeSegment = (value: string): string => (
  value.trim().toLowerCase().replace(/[^a-z0-9_-]/g, '_')
);

const resolveCurrentUserScope = (): string | null => {
  const token = localStorage.getItem('jwtToken');
  if (!token) {
    return null;
  }

  const payload = getTokenPayload(token) as Record<string, unknown> | null;
  if (!payload) {
    return null;
  }

  const userId = typeof payload.userId === 'string' && payload.userId.trim() ? payload.userId : null;
  const username = typeof payload.username === 'string' && payload.username.trim() ? payload.username : null;
  const subject = typeof payload.sub === 'string' && payload.sub.trim() ? payload.sub : null;

  return userId ?? username ?? subject;
};

const getStorageKey = (userScope?: string | null): string => {
  const resolved = userScope ?? resolveCurrentUserScope();
  if (!resolved) {
    return `${STORAGE_KEY_PREFIX}:anonymous`;
  }

  return `${STORAGE_KEY_PREFIX}:${toStorageSafeSegment(resolved)}`;
};

export const getLineChartColors = (userScope?: string | null): ChartLineColors => {
  const fallback = { ...DEFAULT_LINE_COLORS };

  try {
    const raw = localStorage.getItem(getStorageKey(userScope));
    if (!raw) {
      return fallback;
    }

    const parsed = JSON.parse(raw) as Partial<Record<ChartLineColorKey, unknown>>;

    return {
      ph: isHexColor(parsed.ph) ? parsed.ph : fallback.ph,
      water: isHexColor(parsed.water) ? parsed.water : fallback.water,
      temp: isHexColor(parsed.temp) ? parsed.temp : fallback.temp,
      oxygen: isHexColor(parsed.oxygen) ? parsed.oxygen : fallback.oxygen,
    };
  } catch {
    return fallback;
  }
};

export const saveLineChartColors = (colors: ChartLineColors, userScope?: string | null): void => {
  localStorage.setItem(getStorageKey(userScope), JSON.stringify(colors));
};

export const resetLineChartColors = (userScope?: string | null): void => {
  localStorage.removeItem(getStorageKey(userScope));
};
