import type { Device } from './types';

const getDeviceArrayCandidate = (raw: unknown): unknown[] => {
  if (Array.isArray(raw)) {
    return raw;
  }

  if (Array.isArray((raw as { $values?: unknown[] } | null)?.$values)) {
    return (raw as { $values: unknown[] }).$values;
  }

  if (Array.isArray((raw as { devices?: unknown[] } | null)?.devices)) {
    return (raw as { devices: unknown[] }).devices;
  }

  if (Array.isArray((raw as { data?: unknown[] } | null)?.data)) {
    return (raw as { data: unknown[] }).data;
  }

  return [];
};

export const normalizeDevices = (raw: unknown): Device[] => {
  const candidate = getDeviceArrayCandidate(raw);

  return candidate
    .filter((device): device is Record<string, unknown> => (
      typeof device === 'object' && device !== null
    ))
    .map((device) => {
      const id = Number(device.deviceId);
      const name = typeof device.deviceName === 'string' ? device.deviceName : `Device ${id}`;

      return {
        deviceId: Number.isFinite(id) ? id : -1,
        deviceName: name,
        isActive: Boolean(device.isActive),
        createdAt: typeof device.createdAt === 'string' ? device.createdAt : '',
      };
    })
    .filter((device) => device.deviceId >= 0);
};
