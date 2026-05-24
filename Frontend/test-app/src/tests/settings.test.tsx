import { cleanup, render, screen, fireEvent, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import Settings from '../settings';
import { fetchJson } from '../utils/fetch';

vi.mock('../utils/fetch.ts', () => ({
  fetchJson: vi.fn(),
}));

const mockedFetchJson = vi.mocked(fetchJson);

type MockResponseInit = {
  ok?: boolean;
  status?: number;
  body?: unknown;
};

const createResponse = ({ ok = true, status = 200, body = {} }: MockResponseInit = {}) => ({
  ok,
  status,
  text: async () => (typeof body === 'string' ? body : JSON.stringify(body)),
  json: async () => body,
});

type MockResponse = ReturnType<typeof createResponse>;

const baseDevices = [
  {
    deviceId: 1,
    deviceName: 'Tank Alpha',
    isActive: true,
    createdAt: '2026-01-01T00:00:00Z',
  },
  {
    deviceId: 2,
    deviceName: 'Tank Beta',
    isActive: false,
    createdAt: '2026-01-02T00:00:00Z',
  },
];

const pendingInvites = [
  {
    deviceId: 3,
    deviceName: 'Shared Reef',
    ownerName: 'Owner One',
    ownerEmail: 'owner@example.com',
    createdAt: '2026-01-03T00:00:00Z',
  },
];

const sharedUsers = [
  {
    userId: 1,
    username: 'Owner One',
    email: 'owner@example.com',
    type: 'Owner',
  },
  {
    userId: 2,
    username: 'Shared User',
    email: 'shared@example.com',
    type: 'Shared',
  },
];

describe('Settings', () => {
  const originalFetch = globalThis.fetch;

  beforeEach(() => {
    localStorage.setItem('jwtToken', 'valid-token');
    mockedFetchJson.mockResolvedValue(baseDevices as never);

    globalThis.fetch = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const method = init?.method ?? 'GET';

      if (url.includes('/device/pair') && method === 'POST') {
        return createResponse({
          body: {
            code: 'PAIR-1234',
            expiresInMinutes: 1,
          },
        }) as never;
      }

      if (url.includes('/device/1/name') && method === 'PUT') {
        return createResponse({ body: { ok: true } }) as never;
      }

      if (url.includes('/device/1') && method === 'DELETE') {
        return createResponse({ body: { ok: true } }) as never;
      }

      if (url.includes('/device/share/pending') && method === 'GET') {
        return createResponse({ body: pendingInvites }) as never;
      }

      if (url.includes('/device/share/1/users') && method === 'GET') {
        return createResponse({ body: sharedUsers }) as never;
      }

      if (url.includes('/device/share/3') && method === 'POST') {
        return createResponse({ body: { ok: true } }) as never;
      }

      if (url.includes('/device/share/1/2') && method === 'DELETE') {
        return createResponse({ body: { message: 'User access revoked.' } }) as never;
      }

      if (url.includes('/device/decline/3') && method === 'DELETE') {
        return createResponse({ body: { ok: true } }) as never;
      }

      return createResponse({ body: { ok: true } }) as never;
    }) as typeof fetch;
  });

  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.clearAllMocks();
    localStorage.clear();
    globalThis.fetch = originalFetch;
  });

  it('loads and displays the device list', async () => {
    render(<Settings />);

    expect((await screen.findAllByText('Tank Alpha')).length).toBeGreaterThanOrEqual(2);
    expect(screen.getAllByText('Tank Beta').length).toBeGreaterThan(0);
    expect(screen.getAllByText('Active')[0]).toBeDefined();
    expect(screen.getAllByText('Inactive')[0]).toBeDefined();
  });

  it('shows a validation message when pairing is requested without a device name', async () => {
    render(<Settings />);

    fireEvent.click(await screen.findByRole('button', { name: /Generate Pairing Code/i }));

    expect(await screen.findByText('Please enter a device name.')).toBeDefined();
  });

  it('generates a pairing code and starts the expiry timer', async () => {
    const userInput = 'Garden Tank';

    render(<Settings />);

    fireEvent.change(screen.getByLabelText(/Device Name/i), {
      target: { value: userInput },
    });
    fireEvent.click(screen.getByRole('button', { name: /Generate Pairing Code/i }));

    expect(await screen.findByText('PAIR-1234')).toBeDefined();
    expect(screen.getByText('1:00')).toBeDefined();
  });

  it('supports editing a device name', async () => {
    render(<Settings />);

    const editButtons = await screen.findAllByRole('button', { name: /Edit Name/i });
    fireEvent.click(editButtons[0]);

    const editInput = screen.getByLabelText(/Edit name for Tank Alpha/i);
    fireEvent.change(editInput, { target: { value: 'Renamed Tank' } });
    fireEvent.click(screen.getByRole('button', { name: /^Save$/i }));

    await waitFor(() => expect(screen.getAllByText('Renamed Tank').length).toBeGreaterThan(0));
  });

  it('supports removing a device', async () => {
    render(<Settings />);

    const removeButton = await screen.findByLabelText('Remove Tank Alpha');
    fireEvent.click(removeButton);

    const confirmButtons = await screen.findAllByRole('button', { name: /^Confirm$/i });
    const confirmRemove = confirmButtons.find((el) => el.classList.contains('device-confirm-button'));
    if (!confirmRemove) throw new Error('Confirm remove button not found');
    fireEvent.click(confirmRemove);

    await waitFor(() => {
      expect(screen.getAllByText('Inactive').length).toBeGreaterThan(1);
    });
  });

  it('validates manual feeding inputs before saving', async () => {
    render(<Settings />);

    // wait for devices to load into the feed select
    await screen.findAllByText('Tank Alpha');

    const feedDeviceSelect = document.getElementById('feedDevice');
    expect(feedDeviceSelect).toBeTruthy();
    fireEvent.change(feedDeviceSelect as Element, { target: { value: '1' } });

    // wait for any async feed config load to settle so our change won't be overridden
    await waitFor(() => expect((document.getElementById('pelletCount') as HTMLInputElement).value).toBeDefined());

    // invalid rotations (negative) should show a validation message
    fireEvent.change(screen.getByLabelText(/Rotations/i), { target: { value: '-1' } });
    fireEvent.click(screen.getByRole('button', { name: /Confirm Feeding Settings/i }));

    await waitFor(() => {
      const rotationsMsg = screen.queryByText(/Rotations must/i);
      const freqMsg = screen.queryByText(/Frequency must/i);
      expect(rotationsMsg || freqMsg).toBeTruthy();
    });
  });

  it('prompts for login when saving feeding settings without a token', async () => {
    localStorage.removeItem('jwtToken');
    render(<Settings />);

    // wait for devices to load
    await screen.findAllByText('Tank Alpha');

    const feedDeviceSelect = document.getElementById('feedDevice');
    expect(feedDeviceSelect).toBeTruthy();
    fireEvent.change(feedDeviceSelect as Element, { target: { value: '1' } });
    fireEvent.change(screen.getByLabelText(/Rotations/i), { target: { value: '10' } });
    fireEvent.change(screen.getByLabelText(/Feeding Frequency \(minutes\)/i), { target: { value: '180' } });
    fireEvent.click(screen.getByRole('button', { name: /Confirm Feeding Settings/i }));

    expect(await screen.findByText('You must be logged in to save feeding settings.')).toBeDefined();
  });

  it('shows pending invites and accepts one', async () => {
    render(<Settings />);

    fireEvent.click(await screen.findByRole('tab', { name: /Pending Invites/i }));

    expect(await screen.findByText('Shared Reef')).toBeDefined();
    expect(screen.getByText(/Shared by Owner One/i)).toBeDefined();

    fireEvent.click(screen.getByRole('button', { name: /Accept/i }));

    await waitFor(() => {
      expect(screen.getByText('Invite accepted.')).toBeDefined();
      expect(screen.getByText('No pending invites right now.')).toBeDefined();
    });
  });

  it('loads shared users for a tank and revokes access', async () => {
    render(<Settings />);

    fireEvent.click(await screen.findByRole('tab', { name: /Manage Access/i }));

    const tankSelects = screen.getAllByLabelText(/^Tank$/i);
    const manageSelect = tankSelects.find((el) => (el as HTMLElement).id === 'manageDevice');
    if (!manageSelect) throw new Error('manageDevice select not found');
    fireEvent.change(manageSelect, {
      target: { value: '1' },
    });

    expect(await screen.findByText('Shared User')).toBeDefined();
    expect(screen.getByText(/shared@example.com/i)).toBeDefined();

    fireEvent.click(screen.getByRole('button', { name: /Revoke/i }));

    await waitFor(() => {
      expect(screen.getByText('Access revoked.')).toBeDefined();
      expect(screen.getByText('No shared users found for this tank.')).toBeDefined();
    });
  });

  it('saves feeding settings when logged in and sends /feed PUT', async () => {
    render(<Settings />);

    await screen.findAllByText('Tank Alpha');
    const feedDeviceSelect = document.getElementById('feedDevice');
    expect(feedDeviceSelect).toBeTruthy();
    fireEvent.change(feedDeviceSelect as Element, { target: { value: '1' } });

    await waitFor(() => expect((document.getElementById('pelletCount') as HTMLInputElement).value).toBeDefined());

    fireEvent.change(screen.getByLabelText(/Rotations/i), { target: { value: '2' } });
    fireEvent.change(screen.getByLabelText(/Feeding Frequency \(minutes\)/i), { target: { value: '60' } });
    fireEvent.click(screen.getByRole('button', { name: /Confirm Feeding Settings/i }));

    await waitFor(() => {
      const calls = (globalThis.fetch as unknown as any).mock?.calls;
      const feedCall = calls?.find((c: any) => String(c[0]).includes('/feed') && c[1]?.method === 'PUT');
      expect(feedCall).toBeTruthy();
    });
  });

  it('shows validation for fractional rotations', async () => {
    render(<Settings />);

    await screen.findAllByText('Tank Alpha');
    const feedDeviceSelect = document.getElementById('feedDevice');
    fireEvent.change(feedDeviceSelect as Element, { target: { value: '1' } });
    await waitFor(() => expect((document.getElementById('pelletCount') as HTMLInputElement).value).toBeDefined());

    fireEvent.change(screen.getByLabelText(/Rotations/i), { target: { value: '1.5' } });
    fireEvent.click(screen.getByRole('button', { name: /Confirm Feeding Settings/i }));

    await waitFor(() => {
      expect(screen.queryByText(/Rotations must/i)).toBeTruthy();
    });
  });

  it('declines a pending invite', async () => {
    render(<Settings />);

    fireEvent.click(await screen.findByRole('tab', { name: /Pending Invites/i }));
    expect(await screen.findByText('Shared Reef')).toBeDefined();

    fireEvent.click(screen.getByRole('button', { name: /Decline/i }));

    await waitFor(() => {
      expect(screen.getByText('Invite declined.') || screen.queryByText('No pending invites right now.')).toBeTruthy();
    });
  });

  it('cancels editing a device name leaves original name intact', async () => {
    render(<Settings />);

    const editButtons = await screen.findAllByRole('button', { name: /Edit Name/i });
    fireEvent.click(editButtons[0]);

    const editInput = screen.getByLabelText(/Edit name for Tank Alpha/i);
    fireEvent.change(editInput, { target: { value: 'Temp Name' } });
    fireEvent.click(screen.getByRole('button', { name: /^Cancel$/i }));

    await waitFor(() => {
      expect(screen.getAllByText('Tank Alpha').length).toBeGreaterThan(0);
      expect(screen.queryByText('Temp Name')).toBeNull();
    });
  });

  it('cancels device removal when user cancels confirmation', async () => {
    render(<Settings />);

    const removeButton = await screen.findByLabelText('Remove Tank Alpha');
    fireEvent.click(removeButton);

    const cancelBtn = await screen.findByRole('button', { name: /^Cancel$/i });
    fireEvent.click(cancelBtn);

    await waitFor(() => {
      expect(screen.getAllByText('Tank Alpha').length).toBeGreaterThan(0);
    });
  });

  // --- Additional new tests to increase coverage ---
  it('shares a device via API call when share form submitted', async () => {
    render(<Settings />);

    await screen.findAllByText('Tank Alpha');
    const shareDevice = document.getElementById('shareDevice');
    expect(shareDevice).toBeTruthy();
    fireEvent.change(shareDevice as Element, { target: { value: '1' } });

    const shareEmail = document.getElementById('shareEmail') as HTMLInputElement;
    expect(shareEmail).toBeTruthy();
    fireEvent.change(shareEmail, { target: { value: 'friend@example.com' } });

    const shareBtn = screen.getByRole('button', { name: /Send Invite/i });
    fireEvent.click(shareBtn);

    await waitFor(() => {
      const calls = (globalThis.fetch as unknown as any).mock?.calls;
      const shareCall = calls?.find((c: any) => String(c[0]).includes('/device/share') && c[1]?.method === 'POST');
      expect(shareCall).toBeTruthy();
    });
  });

  it('hides feed controls when there are no devices', async () => {
    mockedFetchJson.mockResolvedValueOnce([] as never);
    render(<Settings />);

    // ensure initial fetch completes
    await waitFor(() => expect(mockedFetchJson).toHaveBeenCalled());

    const feedDeviceElm = document.getElementById('feedDevice') as HTMLSelectElement | null;
    expect(feedDeviceElm).toBeTruthy();
    if (feedDeviceElm) {
      // only the placeholder option should be present when there are no devices
      expect(feedDeviceElm.querySelectorAll('option').length).toBeLessThanOrEqual(1);
    }
  });

  it('does not call rename API when saving empty device name', async () => {
    render(<Settings />);

    const editButtons = await screen.findAllByRole('button', { name: /Edit Name/i });
    fireEvent.click(editButtons[0]);

    const editInput = screen.getByLabelText(/Edit name for Tank Alpha/i);
    fireEvent.change(editInput, { target: { value: '' } });
    fireEvent.click(screen.getByRole('button', { name: /^Save$/i }));

    await waitFor(() => {
      const calls = (globalThis.fetch as unknown as any).mock?.calls || [];
      const renameCall = calls.find((c: any) => String(c[0]).includes('/device/1/name') && c[1]?.method === 'PUT');
      expect(renameCall).toBeUndefined();
    });
  });

  it('accepting invite triggers a POST to the pending share endpoint', async () => {
    render(<Settings />);

    fireEvent.click(await screen.findByRole('tab', { name: /Pending Invites/i }));
    expect(await screen.findByText('Shared Reef')).toBeDefined();

    fireEvent.click(screen.getByRole('button', { name: /Accept/i }));

    await waitFor(() => {
      const calls = (globalThis.fetch as unknown as any).mock?.calls;
      const acceptCall = calls?.find((c: any) => String(c[0]).includes('/device/share/3') && c[1]?.method === 'POST');
      expect(acceptCall).toBeTruthy();
    });
  });

  it('revoking access sends DELETE to the correct endpoint', async () => {
    render(<Settings />);

    fireEvent.click(await screen.findByRole('tab', { name: /Manage Access/i }));

    const tankSelects = screen.getAllByLabelText(/^Tank$/i);
    const manageSelect = tankSelects.find((el) => (el as HTMLElement).id === 'manageDevice');
    if (!manageSelect) throw new Error('manageDevice select not found');
    fireEvent.change(manageSelect, { target: { value: '1' } });

    expect(await screen.findByText('Shared User')).toBeDefined();
    fireEvent.click(screen.getByRole('button', { name: /Revoke/i }));

    await waitFor(() => {
      const calls = (globalThis.fetch as unknown as any).mock?.calls;
      const revokeCall = calls?.find((c: any) => String(c[0]).includes('/device/share/1/2') && c[1]?.method === 'DELETE');
      expect(revokeCall).toBeTruthy();
    });
  });

  it('shows API error message when pending invites response is non-ok', async () => {
    const fetchMock = globalThis.fetch as unknown as any;
    const defaultImpl = fetchMock.getMockImplementation?.();

    fetchMock.mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const method = init?.method ?? 'GET';

      if (url.includes('/device/share/pending') && method === 'GET') {
        return createResponse({ ok: false, status: 500, body: 'Failed to load pending invites from API.' }) as never;
      }

      return defaultImpl ? defaultImpl(input, init) : createResponse({ body: { ok: true } });
    });

    render(<Settings />);

    fireEvent.click(await screen.findByRole('tab', { name: /Pending Invites/i }));

    expect(await screen.findByText('Failed to load pending invites from API.')).toBeDefined();
  });

  it('shows fallback error when fetching pending invites throws', async () => {
    const fetchMock = globalThis.fetch as unknown as any;
    const defaultImpl = fetchMock.getMockImplementation?.();

    fetchMock.mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const method = init?.method ?? 'GET';

      if (url.includes('/device/share/pending') && method === 'GET') {
        throw new Error('network down');
      }

      return defaultImpl ? defaultImpl(input, init) : createResponse({ body: { ok: true } });
    });

    render(<Settings />);

    fireEvent.click(await screen.findByRole('tab', { name: /Pending Invites/i }));

    expect(await screen.findByText('An error occurred while loading pending invites.')).toBeDefined();
  });

  it('shows API error message when shared users response is non-ok', async () => {
    const fetchMock = globalThis.fetch as unknown as any;
    const defaultImpl = fetchMock.getMockImplementation?.();

    fetchMock.mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const method = init?.method ?? 'GET';

      if (url.includes('/device/share/1/users') && method === 'GET') {
        return createResponse({ ok: false, status: 500, body: 'Failed to load shared users from API.' }) as never;
      }

      return defaultImpl ? defaultImpl(input, init) : createResponse({ body: { ok: true } });
    });

    render(<Settings />);

    fireEvent.click(await screen.findByRole('tab', { name: /Manage Access/i }));

    const tankSelects = screen.getAllByLabelText(/^Tank$/i);
    const manageSelect = tankSelects.find((el) => (el as HTMLElement).id === 'manageDevice');
    if (!manageSelect) throw new Error('manageDevice select not found');
    fireEvent.change(manageSelect, { target: { value: '1' } });

    expect(await screen.findByText('Failed to load shared users from API.')).toBeDefined();
  });

  it('shows fallback error when fetching shared users throws', async () => {
    const fetchMock = globalThis.fetch as unknown as any;
    const defaultImpl = fetchMock.getMockImplementation?.();

    fetchMock.mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const method = init?.method ?? 'GET';

      if (url.includes('/device/share/1/users') && method === 'GET') {
        throw new Error('shared users fetch failed');
      }

      return defaultImpl ? defaultImpl(input, init) : createResponse({ body: { ok: true } });
    });

    render(<Settings />);

    fireEvent.click(await screen.findByRole('tab', { name: /Manage Access/i }));

    const tankSelects = screen.getAllByLabelText(/^Tank$/i);
    const manageSelect = tankSelects.find((el) => (el as HTMLElement).id === 'manageDevice');
    if (!manageSelect) throw new Error('manageDevice select not found');
    fireEvent.change(manageSelect, { target: { value: '1' } });

    expect(await screen.findByText('An error occurred while loading shared users.')).toBeDefined();
  });

  it('shows JSON message when share invite request is non-ok', async () => {
    const fetchMock = globalThis.fetch as unknown as any;
    const defaultImpl = fetchMock.getMockImplementation?.();

    fetchMock.mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const method = init?.method ?? 'GET';

      if (url.includes('/device/share/1/') && method === 'POST') {
        return createResponse({ ok: false, status: 400, body: { message: 'Invite already exists.' } }) as never;
      }

      return defaultImpl ? defaultImpl(input, init) : createResponse({ body: { ok: true } });
    });

    render(<Settings />);

    await screen.findAllByText('Tank Alpha');
    fireEvent.change(document.getElementById('shareDevice') as Element, { target: { value: '1' } });
    fireEvent.change(document.getElementById('shareEmail') as Element, { target: { value: 'friend@example.com' } });
    fireEvent.click(screen.getByRole('button', { name: /Send Invite/i }));

    expect(await screen.findByText('Invite already exists.')).toBeDefined();
  });

  it('falls back to text message when share invite error body is not JSON', async () => {
    const fetchMock = globalThis.fetch as unknown as any;
    const defaultImpl = fetchMock.getMockImplementation?.();

    fetchMock.mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const method = init?.method ?? 'GET';

      if (url.includes('/device/share/1/') && method === 'POST') {
        return {
          ok: false,
          status: 500,
          json: async () => {
            throw new Error('invalid json');
          },
          text: async () => 'Invite endpoint unavailable.',
        } as never;
      }

      return defaultImpl ? defaultImpl(input, init) : createResponse({ body: { ok: true } });
    });

    render(<Settings />);

    await screen.findAllByText('Tank Alpha');
    fireEvent.change(document.getElementById('shareDevice') as Element, { target: { value: '1' } });
    fireEvent.change(document.getElementById('shareEmail') as Element, { target: { value: 'friend@example.com' } });
    fireEvent.click(screen.getByRole('button', { name: /Send Invite/i }));

    expect(await screen.findByText('Invite endpoint unavailable.')).toBeDefined();
  });

  it('shows JSON message when revoke access request is non-ok', async () => {
    const fetchMock = globalThis.fetch as unknown as any;
    const defaultImpl = fetchMock.getMockImplementation?.();

    fetchMock.mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const method = init?.method ?? 'GET';

      if (url.includes('/device/share/1/2') && method === 'DELETE') {
        return createResponse({ ok: false, status: 400, body: { message: 'Cannot revoke this user.' } }) as never;
      }

      return defaultImpl ? defaultImpl(input, init) : createResponse({ body: { ok: true } });
    });

    render(<Settings />);

    fireEvent.click(await screen.findByRole('tab', { name: /Manage Access/i }));
    const tankSelects = screen.getAllByLabelText(/^Tank$/i);
    const manageSelect = tankSelects.find((el) => (el as HTMLElement).id === 'manageDevice');
    if (!manageSelect) throw new Error('manageDevice select not found');
    fireEvent.change(manageSelect, { target: { value: '1' } });

    expect(await screen.findByText('Shared User')).toBeDefined();
    fireEvent.click(screen.getByRole('button', { name: /Revoke/i }));

    expect(await screen.findByText('Cannot revoke this user.')).toBeDefined();
  });

  it('falls back to text message when revoke access error body is not JSON', async () => {
    const fetchMock = globalThis.fetch as unknown as any;
    const defaultImpl = fetchMock.getMockImplementation?.();

    fetchMock.mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const method = init?.method ?? 'GET';

      if (url.includes('/device/share/1/2') && method === 'DELETE') {
        return {
          ok: false,
          status: 500,
          json: async () => {
            throw new Error('invalid json');
          },
          text: async () => 'Revoke service unavailable.',
        } as never;
      }

      return defaultImpl ? defaultImpl(input, init) : createResponse({ body: { ok: true } });
    });

    render(<Settings />);

    fireEvent.click(await screen.findByRole('tab', { name: /Manage Access/i }));
    const tankSelects = screen.getAllByLabelText(/^Tank$/i);
    const manageSelect = tankSelects.find((el) => (el as HTMLElement).id === 'manageDevice');
    if (!manageSelect) throw new Error('manageDevice select not found');
    fireEvent.change(manageSelect, { target: { value: '1' } });

    expect(await screen.findByText('Shared User')).toBeDefined();
    fireEvent.click(screen.getByRole('button', { name: /Revoke/i }));

    expect(await screen.findByText('Revoke service unavailable.')).toBeDefined();
  });

  it('shows response text when feed config load returns non-ok', async () => {
    const fetchMock = globalThis.fetch as unknown as any;
    const defaultImpl = fetchMock.getMockImplementation?.();

    fetchMock.mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const method = init?.method ?? 'GET';

      if (url.includes('/feed/user/1') && method === 'GET') {
        return createResponse({ ok: false, status: 500, body: 'Server denied feeding schedule.' }) as never;
      }

      return defaultImpl ? defaultImpl(input, init) : createResponse({ body: { ok: true } });
    });

    render(<Settings />);

    await screen.findAllByText('Tank Alpha');
    fireEvent.change(document.getElementById('feedDevice') as Element, { target: { value: '1' } });

    expect(await screen.findByText('Server denied feeding schedule.')).toBeDefined();
    expect((document.getElementById('pelletCount') as HTMLInputElement).value).toBe('');
    expect((document.getElementById('feedFrequencyMinutes') as HTMLInputElement).value).toBe('');
  });

  it('shows fallback message when feed config load throws', async () => {
    const fetchMock = globalThis.fetch as unknown as any;
    const defaultImpl = fetchMock.getMockImplementation?.();

    fetchMock.mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const method = init?.method ?? 'GET';

      if (url.includes('/feed/user/1') && method === 'GET') {
        throw new Error('feed fetch failed');
      }

      return defaultImpl ? defaultImpl(input, init) : createResponse({ body: { ok: true } });
    });

    render(<Settings />);

    await screen.findAllByText('Tank Alpha');
    fireEvent.change(document.getElementById('feedDevice') as Element, { target: { value: '1' } });

    expect(await screen.findByText('Error loading feeding schedule.')).toBeDefined();
  });

  it('updates all chart line colors and saves them', async () => {
    render(<Settings />);

    const phInput = document.getElementById('lineColorPh') as HTMLInputElement;
    const waterInput = document.getElementById('lineColorWater') as HTMLInputElement;
    const tempInput = document.getElementById('lineColorTemp') as HTMLInputElement;
    const oxygenInput = document.getElementById('lineColorOxygen') as HTMLInputElement;

    fireEvent.change(phInput, { target: { value: '#111111' } });
    fireEvent.change(waterInput, { target: { value: '#222222' } });
    fireEvent.change(tempInput, { target: { value: '#333333' } });
    fireEvent.change(oxygenInput, { target: { value: '#444444' } });

    expect(phInput.value.toLowerCase()).toBe('#111111');
    expect(waterInput.value.toLowerCase()).toBe('#222222');
    expect(tempInput.value.toLowerCase()).toBe('#333333');
    expect(oxygenInput.value.toLowerCase()).toBe('#444444');

    fireEvent.click(screen.getByRole('button', { name: /Save Line Colors/i }));

    expect(await screen.findByText('Line colors saved. Open Dashboard to view changes.')).toBeDefined();
  });

  it('resets chart line colors to defaults', async () => {
    render(<Settings />);

    const phInput = document.getElementById('lineColorPh') as HTMLInputElement;
    fireEvent.change(phInput, { target: { value: '#111111' } });
    expect(phInput.value.toLowerCase()).toBe('#111111');

    fireEvent.click(screen.getByRole('button', { name: /Reset Defaults/i }));

    expect(await screen.findByText('Line colors reset to defaults.')).toBeDefined();
    expect(phInput.value.toLowerCase()).not.toBe('#111111');
  });

  it('disables Edit Name when a remove confirmation is open for the same device', async () => {
    render(<Settings />);

    const removeButton = await screen.findByLabelText('Remove Tank Alpha');
    fireEvent.click(removeButton);

    const editButtons = await screen.findAllByRole('button', { name: /Edit Name/i });
    const alphaEditButton = editButtons[0] as HTMLButtonElement;
    expect(alphaEditButton.disabled).toBe(true);
  });

  it('disables save and cancel while rename request is in flight', async () => {
    let resolveRename: ((value: MockResponse) => void) | undefined;
    const fetchMock = globalThis.fetch as unknown as any;
    const defaultImpl = fetchMock.getMockImplementation?.();

    fetchMock.mockImplementation((input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const method = init?.method ?? 'GET';

      if (url.includes('/device/1/name') && method === 'PUT') {
        return new Promise<MockResponse>((resolve) => {
          resolveRename = resolve;
        });
      }

      return defaultImpl ? defaultImpl(input, init) : createResponse({ body: { ok: true } });
    });

    render(<Settings />);

    const editButtons = await screen.findAllByRole('button', { name: /Edit Name/i });
    fireEvent.click(editButtons[0]);
    fireEvent.change(screen.getByLabelText(/Edit name for Tank Alpha/i), { target: { value: 'Loading Rename' } });
    fireEvent.click(screen.getByRole('button', { name: /^Save$/i }));

    const saveButton = screen.getByRole('button', { name: /^Save$/i }) as HTMLButtonElement;
    const cancelButton = screen.getByRole('button', { name: /^Cancel$/i }) as HTMLButtonElement;
    expect(saveButton.disabled).toBe(true);
    expect(cancelButton.disabled).toBe(true);

    if (resolveRename) {
      resolveRename(createResponse({ body: { ok: true } }));
    }

    await waitFor(() => {
      expect(screen.queryByLabelText(/Edit name for Tank Alpha/i)).toBeNull();
    });
  });

  it('disables remove confirmation buttons while remove request is in flight', async () => {
    let resolveRemove: ((value: MockResponse) => void) | undefined;
    const fetchMock = globalThis.fetch as unknown as any;
    const defaultImpl = fetchMock.getMockImplementation?.();

    fetchMock.mockImplementation((input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const method = init?.method ?? 'GET';

      if (url.includes('/device/1') && method === 'DELETE') {
        return new Promise<MockResponse>((resolve) => {
          resolveRemove = resolve;
        });
      }

      return defaultImpl ? defaultImpl(input, init) : createResponse({ body: { ok: true } });
    });

    render(<Settings />);

    const removeButton = await screen.findByLabelText('Remove Tank Alpha');
    fireEvent.click(removeButton);

    const confirmButtons = await screen.findAllByRole('button', { name: /^Confirm$/i });
    const confirmRemove = confirmButtons.find((el) => el.classList.contains('device-confirm-button')) as HTMLButtonElement;
    if (!confirmRemove) throw new Error('Confirm remove button not found');

    fireEvent.click(confirmRemove);

    const cancelButtons = screen.getAllByRole('button', { name: /^Cancel$/i });
    const removeCancel = cancelButtons.find((el) => el.classList.contains('device-action-button-secondary')) as HTMLButtonElement;
    expect(confirmRemove.disabled).toBe(true);
    expect(removeCancel.disabled).toBe(true);

    if (resolveRemove) {
      resolveRemove(createResponse({ body: { ok: true } }));
    }

    await waitFor(() => {
      expect(screen.getAllByText('Inactive').length).toBeGreaterThan(1);
    });
  });
});
