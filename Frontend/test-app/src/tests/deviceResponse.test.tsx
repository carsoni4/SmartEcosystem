import { describe, expect, it } from 'vitest';
import { normalizeDevices } from '../utils/deviceResponse';

describe('normalizeDevices', () => {
  it('normalizes a raw array of devices', () => {
    const result = normalizeDevices([
      { deviceId: 7, deviceName: 'Alpha', isActive: true, createdAt: '2026-01-01T00:00:00Z' },
    ]);

    expect(result).toEqual([
      { deviceId: 7, deviceName: 'Alpha', isActive: true, createdAt: '2026-01-01T00:00:00Z' },
    ]);
  });

  it('reads devices from $values collections', () => {
    const result = normalizeDevices({
      $values: [
        { deviceId: 8, deviceName: 'Beta', isActive: false, createdAt: '2026-01-02T00:00:00Z' },
      ],
    });

    expect(result[0].deviceName).toBe('Beta');
  });

  it('reads devices from devices and data wrappers', () => {
    const devicesResult = normalizeDevices({
      devices: [
        { deviceId: 9, deviceName: 'Gamma', isActive: true, createdAt: '2026-01-03T00:00:00Z' },
      ],
    });

    const dataResult = normalizeDevices({
      data: [
        { deviceId: 10, deviceName: 'Delta', isActive: false, createdAt: '2026-01-04T00:00:00Z' },
      ],
    });

    expect(devicesResult[0].deviceId).toBe(9);
    expect(dataResult[0].deviceId).toBe(10);
  });

  it('filters invalid devices and fills defaults', () => {
    const result = normalizeDevices({
      $values: [
        { deviceId: 'not-a-number', isActive: 'yes' },
        null,
        { deviceId: 11, deviceName: 123, createdAt: 42 },
      ],
    });

    expect(result).toEqual([
      { deviceId: 11, deviceName: 'Device 11', isActive: false, createdAt: '' },
    ]);
  });

  it('returns an empty array for missing or unsupported inputs', () => {
    expect(normalizeDevices(null)).toEqual([]);
    expect(normalizeDevices({})).toEqual([]);
  });
});